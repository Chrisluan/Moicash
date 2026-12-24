using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Api.Infra;
using Api.Infra.Planilhas;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Investimentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Investimentos;

public sealed record DadosOperacao(
    Guid AtivoId,
    TipoOperacao Tipo,
    DateOnly Data,
    string? Quantidade = null,
    long ValorCentavos = 0,
    long CustosCentavos = 0,
    long ImpostoRetidoCentavos = 0,
    string? Cambio = null,
    string? Instituicao = null);

public sealed record DadosLoteOperacoes([property: Required, MinLength(1), MaxLength(500)] IReadOnlyList<DadosOperacao> Operacoes);

public sealed record LoteOperacoes(int Criadas);

public sealed record ConsultaOperacoes(
    Guid? AtivoId,
    string? Cursor,
    [property: Range(1, 200)][property: DefaultValue(50)] int Limite = 50);

public sealed record OperacaoResumo(
    Guid Id,
    long Rev,
    Guid AtivoId,
    TipoOperacao Tipo,
    DateOnly Data,
    string Quantidade,
    long ValorCentavos,
    long CustosCentavos,
    long ImpostoRetidoCentavos,
    string Cambio,
    string? Instituicao);

public sealed record PaginaOperacoes(IReadOnlyList<OperacaoResumo> Itens, string? Proximo);

public sealed class ServicoOperacoes(FinancasContexto contexto, SessaoAtual sessao)
{
    private const int MaximoPorEspaco = 50_000;

    public async Task<PaginaOperacoes> ListarAsync(ConsultaOperacoes consulta, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Investimentos, NivelAcesso.Leitura);
        var cursor = CursorData.Ler(consulta.Cursor);
        var operacoes = await contexto.Operacoes.AsNoTracking()
            .Where(o => consulta.AtivoId == null || o.AtivoId == consulta.AtivoId)
            .Where(o => cursor == null || o.Data < cursor.Data || (o.Data == cursor.Data && o.Id < cursor.Id))
            .OrderByDescending(o => o.Data).ThenByDescending(o => o.Id)
            .Take(consulta.Limite + 1)
            .ToListAsync(cancelamento);
        var visiveis = operacoes.Take(consulta.Limite).ToList();
        return new PaginaOperacoes(
            visiveis.ConvertAll(Resumir),
            operacoes.Count > consulta.Limite ? new CursorData(visiveis[^1].Data, 0, visiveis[^1].Id).ToString() : null);
    }

    public async Task<OperacaoResumo> CriarAsync(DadosOperacao dados, CancellationToken cancelamento) =>
        Resumir((await CriarTodasAsync([dados], cancelamento))[0]);

    public async Task<LoteOperacoes> CriarLoteAsync(DadosLoteOperacoes dados, CancellationToken cancelamento) =>
        new((await CriarTodasAsync(dados.Operacoes, cancelamento)).Count);

    public Task<OperacaoResumo> AlterarAsync(Guid id, long rev, DadosOperacao dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var operacao = await BuscarAsync(id, rev, cancelamento);
            var anterior = operacao.AtivoId;
            await PreencherAsync(operacao, dados, cancelamento);
            await ConferirAsync([anterior, operacao.AtivoId], [operacao], null, cancelamento);
            await contexto.SaveChangesAsync(cancelamento);
            return Resumir(operacao);
        },
        cancelamento);

    public Task<int> ExcluirAsync(Guid id, long rev, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var operacao = await BuscarAsync(id, rev, cancelamento);
            await ConferirAsync([operacao.AtivoId], [], operacao.Id, cancelamento);
            contexto.Operacoes.Remove(operacao);
            return await contexto.SaveChangesAsync(cancelamento);
        },
        cancelamento);

    public async Task<Tabela> ExportarAsync(CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Investimentos, NivelAcesso.Leitura);
        var linhas = await (
            from o in contexto.Operacoes
            join a in contexto.Ativos on o.AtivoId equals a.Id
            orderby o.Data, o.Id
            select new { Operacao = o, a.Nome, a.Codigo })
            .AsNoTracking()
            .ToListAsync(cancelamento);
        return new Tabela(
            "investimentos",
            LeitorNota.Colunas,
            linhas.ConvertAll(l => new object?[]
            {
                l.Operacao.Data,
                l.Codigo ?? l.Nome,
                LeitorNota.NomeDe(l.Operacao.Tipo),
                Numero.Texto(l.Operacao.Quantidade).Replace('.', ','),
                new Dinheiro(l.Operacao.ValorCentavos),
                new Dinheiro(l.Operacao.CustosCentavos),
                new Dinheiro(l.Operacao.ImpostoRetidoCentavos),
                Numero.Texto(l.Operacao.Cambio).Replace('.', ','),
                l.Operacao.Instituicao,
            }));
    }

    private static OperacaoResumo Resumir(Operacao operacao) => new(
        operacao.Id,
        operacao.Rev,
        operacao.AtivoId,
        operacao.Tipo,
        operacao.Data,
        Numero.Texto(operacao.Quantidade),
        operacao.ValorCentavos,
        operacao.CustosCentavos,
        operacao.ImpostoRetidoCentavos,
        Numero.Texto(operacao.Cambio),
        operacao.Instituicao);

    private Task<List<Operacao>> CriarTodasAsync(IReadOnlyList<DadosOperacao> todas, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            if (await contexto.Operacoes.CountAsync(cancelamento) + todas.Count > MaximoPorEspaco)
            {
                throw ErroAplicacao.Conflito("limite_operacoes", $"Cada espaço guarda até {MaximoPorEspaco} operações");
            }

            var agora = DateTimeOffset.UtcNow;
            var novas = new List<Operacao>();
            foreach (var dados in todas)
            {
                var operacao = new Operacao
                {
                    TenantId = sessao.Membro.TenantId,
                    Id = Guid.CreateVersion7(agora.AddMilliseconds(novas.Count)),
                    CriadoEm = agora.UtcDateTime,
                };
                await PreencherAsync(operacao, dados, cancelamento);
                novas.Add(operacao);
            }

            await ConferirAsync(novas.Select(n => n.AtivoId), novas, null, cancelamento);
            contexto.Operacoes.AddRange(novas);
            await contexto.SaveChangesAsync(cancelamento);
            return novas;
        },
        cancelamento);

    private async Task PreencherAsync(Operacao operacao, DadosOperacao dados, CancellationToken cancelamento)
    {
        var ativo = await contexto.Ativos.FindAsync([sessao.Membro.TenantId, dados.AtivoId], cancelamento);
        if (ativo is null || ativo.ExcluidoEm is not null)
        {
            throw ErroAplicacao.Invalido("referencia_invalida", "Escolha um investimento deste espaço");
        }

        operacao.Definir(
            ativo,
            dados.Tipo,
            dados.Data,
            dados.Quantidade,
            dados.ValorCentavos,
            dados.CustosCentavos,
            dados.ImpostoRetidoCentavos,
            await CambioAsync(ativo, dados, cancelamento),
            dados.Instituicao);
    }

    private async Task<decimal> CambioAsync(Ativo ativo, DadosOperacao dados, CancellationToken cancelamento)
    {
        if (ativo.Moeda == Conta.MoedaPadrao)
        {
            return 1m;
        }

        if (dados.Cambio is not null)
        {
            return Numero.Ler(dados.Cambio);
        }

        var valor = await contexto.Cambios
            .Where(c => c.Moeda == ativo.Moeda && c.Data <= dados.Data)
            .OrderByDescending(c => c.Data)
            .Select(c => (decimal?)c.Valor)
            .FirstOrDefaultAsync(cancelamento);
        return valor ?? throw ErroAplicacao.Invalido("cambio_ausente", $"Informe a cotação de {ativo.Moeda} em reais na data da operação");
    }

    private async Task ConferirAsync(
        IEnumerable<Guid> ativoIds,
        IReadOnlyList<Operacao> alteradas,
        Guid? excluida,
        CancellationToken cancelamento)
    {
        var ids = ativoIds.ToHashSet();
        var novas = alteradas.Select(a => a.Id).ToHashSet();
        var atuais = await contexto.Operacoes.AsNoTracking()
            .Where(o => ids.Contains(o.AtivoId) && o.Id != excluida)
            .ToListAsync(cancelamento);
        var porAtivo = atuais.Where(o => !novas.Contains(o.Id)).Concat(alteradas).ToLookup(o => o.AtivoId);
        foreach (var ativo in await contexto.Ativos.Where(a => ids.Contains(a.Id)).ToListAsync(cancelamento))
        {
            Posicao.Calcular(ativo, porAtivo[ativo.Id]);
        }
    }

    private async Task<Operacao> BuscarAsync(Guid id, long rev, CancellationToken cancelamento)
    {
        var operacao = await contexto.Operacoes.SingleOrDefaultAsync(o => o.Id == id, cancelamento) ?? throw ErroAplicacao.NaoEncontrado();
        RevEsperada.Conferir(operacao, rev);
        return operacao;
    }

    private Task<T> GravarAsync<T>(Func<Task<T>> acao, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Investimentos, NivelAcesso.Escrita);
        return contexto.ComTravaAsync(sessao.Membro.TenantId, acao, cancelamento);
    }
}
