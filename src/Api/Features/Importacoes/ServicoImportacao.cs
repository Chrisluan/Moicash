using Api.Features.Cartoes;
using Api.Features.Lancamentos;
using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Dominio.Importacoes;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Importacoes;

public sealed class ServicoImportacao(
    FinancasContexto contexto,
    SessaoAtual sessao,
    AcervoLancamentos acervo,
    ValidadorLancamento validador,
    ServicoSituacao situacao,
    AtribuidorFaturas atribuidor,
    CalendarioTenant calendario,
    TimeProvider relogio)
{
    public async Task<ResultadoImportacao> AplicarAsync(DadosImportacao dados, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Escrita);
        return await contexto.ComTravaAsync(
            sessao.Membro.TenantId,
            async () =>
            {
                var registros = await RegistrosAsync(dados.Linhas, cancelamento);
                var vivos = await VivosAsync(registros.Values, cancelamento);
                var (criados, casados) = (0, 0);
                foreach (var linha in dados.Linhas)
                {
                    var registro = registros.GetValueOrDefault((linha.ContaId, linha.Chave));
                    if (registro is not null && vivos.Contains(registro.LancamentoId))
                    {
                        continue;
                    }

                    var lancamento = await GravarLinhaAsync(linha, cancelamento);
                    if (dados.Conciliar && lancamento.ConfirmadoEm is not null)
                    {
                        lancamento.Conciliar(linha.ContaId, relogio.GetUtcNow().UtcDateTime);
                        contexto.Tocar(lancamento);
                    }

                    if (registro is null)
                    {
                        registro = new Importacao { TenantId = sessao.Membro.TenantId, Id = Guid.CreateVersion7(), ContaId = linha.ContaId, Chave = linha.Chave };
                        contexto.Importacoes.Add(registro);
                        registros.Add((linha.ContaId, linha.Chave), registro);
                    }

                    registro.LancamentoId = lancamento.Id;
                    registro.CriadoEm = relogio.GetUtcNow().UtcDateTime;
                    vivos.Add(lancamento.Id);
                    criados += linha.LancamentoId is null ? 1 : 0;
                    casados += linha.LancamentoId is null ? 0 : 1;
                }

                await contexto.SaveChangesAsync(cancelamento);
                return new ResultadoImportacao(criados, casados, dados.Linhas.Count - criados - casados);
            },
            cancelamento);
    }

    private static bool Corresponde(Lancamento lancamento, LinhaImportar linha) =>
        (lancamento.ContaId == linha.ContaId && lancamento.ValorCentavos == linha.Valor())
        || lancamento.ItensAtivos.Any(i => i.ContaDestinoId == linha.ContaId && i.ValorDestinoCentavos == linha.Valor());

    private async Task<Lancamento> GravarLinhaAsync(LinhaImportar linha, CancellationToken cancelamento)
    {
        try
        {
            return linha.LancamentoId is { } id ? await CasarAsync(id, linha, cancelamento) : await CriarAsync(linha, cancelamento);
        }
        catch (ErroAplicacao erro) when (erro.Tipo is TipoErro.Invalido or TipoErro.Conflito)
        {
            throw new ErroAplicacao(erro.Tipo, erro.Codigo, $"Linha {linha.Numero}: {erro.Message}");
        }
    }

    private async Task<Lancamento> CriarAsync(LinhaImportar linha, CancellationToken cancelamento)
    {
        ValidadorLancamento.ExigirDatas(linha.DataPrevista, linha.DataEfetiva, linha.DataCompetencia);
        var modelo = await validador.ValidarAsync(linha.ComoModelo(), null, cancelamento);
        var agora = relogio.GetUtcNow().UtcDateTime;
        var lancamento = acervo.Novo(null, modelo, agora);
        lancamento.Datar(linha.DataPrevista, linha.DataCompetencia ?? linha.DataPrevista);
        lancamento.Efetivar(linha.DataEfetiva, await calendario.HojeAsync(cancelamento), agora);
        await atribuidor.AtribuirAsync([lancamento], null, cancelamento);
        return lancamento;
    }

    private async Task<Lancamento> CasarAsync(Guid id, LinhaImportar linha, CancellationToken cancelamento)
    {
        var lancamento = await acervo.Visiveis().SingleOrDefaultAsync(l => l.Id == id, cancelamento) ?? throw ErroAplicacao.NaoEncontrado();
        validador.ExigirEscrita(lancamento);
        if (!Corresponde(lancamento, linha))
        {
            throw ErroAplicacao.Conflito("casamento_invalido", "O lançamento escolhido mudou. Envie o arquivo de novo");
        }

        if (lancamento.ConfirmadoEm is null && linha.DataEfetiva is { } data)
        {
            await situacao.ConfirmarAsync(lancamento, new ConfirmacaoLancamento(data), cancelamento);
        }

        return lancamento;
    }

    private async Task<Dictionary<(Guid ContaId, string Chave), Importacao>> RegistrosAsync(
        IReadOnlyList<LinhaImportar> linhas,
        CancellationToken cancelamento)
    {
        var contas = linhas.Select(l => l.ContaId).Distinct().ToList();
        var chaves = linhas.Select(l => l.Chave).Distinct().ToList();
        return await contexto.Importacoes
            .Where(i => contas.Contains(i.ContaId) && chaves.Contains(i.Chave))
            .ToDictionaryAsync(i => (i.ContaId, i.Chave), cancelamento);
    }

    private async Task<HashSet<Guid>> VivosAsync(IEnumerable<Importacao> registros, CancellationToken cancelamento)
    {
        var ids = registros.Select(r => r.LancamentoId).ToList();
        return await contexto.Lancamentos.Where(l => ids.Contains(l.Id)).Select(l => l.Id).ToHashSetAsync(cancelamento);
    }
}
