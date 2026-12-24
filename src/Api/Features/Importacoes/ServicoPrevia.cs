using Api.Features.Regras;
using Api.Features.Relatorios;
using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Importacoes;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Importacoes;

public sealed class ServicoPrevia(
    FinancasContexto contexto,
    SessaoAtual sessao,
    CalendarioTenant calendario,
    NomesCadastros nomes,
    ServicoRegras regras)
{
    public async Task<PreviaImportacao> MontarAsync(
        IFormFile arquivo,
        Guid? contaId,
        bool inverter,
        CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Escrita);
        var contas = (await contexto.Contas.AsNoTracking().OrderBy(c => c.Id).ToListAsync(cancelamento)).FindAll(c => sessao.PodeLerConta(c.Id));
        var escolhida = contaId is { } id ? contas.Find(c => c.Id == id) ?? throw ErroAplicacao.NaoEncontrado() : null;
        var lidas = await LeitorArquivo.LerAsync(arquivo, cancelamento);
        var interprete = new InterpreteLinhas(
            contas,
            escolhida,
            inverter,
            await calendario.HojeAsync(cancelamento),
            await contexto.Categorias.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Tipo, cancelamento),
            await nomes.LerAsync(Agrupamento.Categoria, cancelamento),
            await nomes.LerAsync(Agrupamento.Centro, cancelamento),
            await nomes.LerAsync(Agrupamento.Projeto, cancelamento),
            await nomes.LerAsync(Agrupamento.Contato, cancelamento),
            await nomes.LerAsync(Agrupamento.Tag, cancelamento),
            c => sessao.Membro.NivelNaConta(c) >= NivelAcesso.Escrita);
        var classificador = await regras.ClassificadorAsync(cancelamento);
        var linhas = interprete.Interpretar(lidas)
            .ConvertAll(l => l.Dados is { } dados ? l with { Dados = classificador.Classificar(dados) } : l);
        return new PreviaImportacao(await SituarAsync(linhas, cancelamento));
    }

    private static CasamentoPrevia? Escolher(LinhaImportar linha, int distancia, List<Candidato> candidatos)
    {
        var escolhido = candidatos
            .Where(c => Math.Abs(c.Data.DayNumber - linha.DataReal().DayNumber) == distancia)
            .OrderByDescending(c => string.Equals(c.Descricao, linha.Descricao, StringComparison.OrdinalIgnoreCase))
            .ThenBy(c => c.Id)
            .FirstOrDefault();
        return escolhido is null ? null : new CasamentoPrevia(escolhido.Id, escolhido.Data, escolhido.Descricao, escolhido.Confirmado);
    }

    private async Task<List<LinhaPrevia>> SituarAsync(List<LinhaPrevia> linhas, CancellationToken cancelamento)
    {
        var validas = linhas.Select(l => l.Dados).OfType<LinhaImportar>().ToList();
        var contas = validas.Select(l => l.ContaId).Distinct().ToList();
        var chaves = validas.Select(l => l.Chave).Distinct().ToList();
        var repetidas = (await contexto.Importacoes
                .Where(i => contas.Contains(i.ContaId) && chaves.Contains(i.Chave))
                .Where(i => contexto.Lancamentos.Any(l => l.Id == i.LancamentoId))
                .Select(i => new { i.ContaId, i.Chave })
                .ToListAsync(cancelamento))
            .Select(i => (i.ContaId, i.Chave))
            .ToHashSet();
        var livres = validas.FindAll(l => !repetidas.Contains((l.ContaId, l.Chave)));
        var casamentos = await CasarAsync(livres, contas, cancelamento);
        return linhas.ConvertAll(l => l.Dados switch
        {
            null => l,
            { } dados when repetidas.Contains((dados.ContaId, dados.Chave)) => l with { Situacao = SituacaoImportacao.Repetida },
            { } dados when casamentos.TryGetValue(dados.Numero, out var casamento) =>
                l with { Situacao = SituacaoImportacao.Casada, Casamento = casamento },
            _ => l,
        });
    }

    private async Task<Dictionary<int, CasamentoPrevia>> CasarAsync(
        List<LinhaImportar> linhas,
        List<Guid> contas,
        CancellationToken cancelamento)
    {
        var casamentos = new Dictionary<int, CasamentoPrevia>();
        if (linhas.Count == 0)
        {
            return casamentos;
        }

        var candidatos = (await CandidatosAsync(linhas, contas, cancelamento))
            .GroupBy(c => (c.ContaId, c.Valor))
            .ToDictionary(g => g.Key, g => g.ToList());
        for (var distancia = 0; distancia <= Importacao.DiasDeTolerancia; distancia++)
        {
            foreach (var linha in linhas.Where(l => !casamentos.ContainsKey(l.Numero)))
            {
                if (candidatos.TryGetValue((linha.ContaId, linha.Valor()), out var iguais)
                    && Escolher(linha, distancia, iguais) is { } casamento)
                {
                    casamentos.Add(linha.Numero, casamento);
                    iguais.RemoveAll(c => c.Id == casamento.LancamentoId);
                }
            }
        }

        return casamentos;
    }

    private async Task<List<Candidato>> CandidatosAsync(
        List<LinhaImportar> linhas,
        List<Guid> contas,
        CancellationToken cancelamento)
    {
        var de = linhas.Min(l => l.DataReal()).AddDays(-Importacao.DiasDeTolerancia);
        var ate = linhas.Max(l => l.DataReal()).AddDays(Importacao.DiasDeTolerancia);
        var valores = linhas.Select(l => l.Valor()).Distinct().ToList();
        var legiveis = sessao.ContasLegiveis();
        var doPeriodo = contexto.Lancamentos
            .Where(l => l.Data >= de && l.Data <= ate)
            .Where(l => legiveis == null || legiveis.Contains(l.ContaId));
        var saidas = await doPeriodo
            .Where(l => contas.Contains(l.ContaId) && valores.Contains(l.ValorCentavos))
            .Where(l => !contexto.Importacoes.Any(i => i.LancamentoId == l.Id && i.ContaId == l.ContaId))
            .Select(l => new Candidato(l.Id, l.ContaId, l.ValorCentavos, l.Data, l.Descricao, l.ConfirmadoEm != null))
            .ToListAsync(cancelamento);
        var entradas = await (
            from l in doPeriodo
            join i in contexto.LancamentoItens on l.Id equals i.LancamentoId
            where i.ContaDestinoId != null && contas.Contains(i.ContaDestinoId.Value) && valores.Contains(i.ValorDestinoCentavos!.Value)
            where !contexto.Importacoes.Any(m => m.LancamentoId == l.Id && m.ContaId == i.ContaDestinoId)
            select new Candidato(l.Id, i.ContaDestinoId!.Value, i.ValorDestinoCentavos!.Value, l.Data, l.Descricao, l.ConfirmadoEm != null))
            .ToListAsync(cancelamento);
        return [.. saidas, .. entradas];
    }

    private sealed record Candidato(Guid Id, Guid ContaId, long Valor, DateOnly Data, string Descricao, bool Confirmado);
}
