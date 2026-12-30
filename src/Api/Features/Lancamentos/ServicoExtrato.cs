using Api.Features.Cartoes;
using Api.Features.Transferencias;
using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Lancamentos;

public sealed class ServicoExtrato(
    FinancasContexto contexto,
    SessaoAtual sessao,
    CalendarioTenant calendario,
    ServicoQuadros quadros,
    PrevisaoTransferencias transferencias)
{
    public async Task<Extrato> ExtratoAsync(Guid contaId, ConsultaExtrato consulta, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        await using var retrato = await contexto.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead, cancelamento);
        var conta = await contexto.Contas.AsNoTracking().SingleOrDefaultAsync(c => c.Id == contaId, cancelamento);
        if (conta is null || !sessao.PodeLerConta(contaId))
        {
            throw ErroAplicacao.NaoEncontrado();
        }

        var hoje = await calendario.HojeAsync(cancelamento);
        var cursor = CursorData.Ler(consulta.Cursor);
        var previstos = (await PreverAsync(cancelamento)).Where(m => m.ContaId == contaId).ToList();
        var anterior = await SaldoAnteriorAsync(conta, previstos, consulta.De, cursor, hoje, cancelamento);
        var origem = Depois(Origens(hoje).Where(m => m.ContaId == contaId), consulta, cursor);
        var destino = Depois(Destinos(hoje).Where(m => m.ContaId == contaId), consulta, cursor);
        var movimentos = await PrimeirosAsync(origem, consulta.Limite, cancelamento);
        movimentos.AddRange(await PrimeirosAsync(destino, consulta.Limite, cancelamento));
        movimentos.AddRange(previstos.Where(m => m.Data >= consulta.De && m.Data <= consulta.Ate && (cursor is null || Comparar(m, cursor) > 0)));
        movimentos.Sort((a, b) => Comparar(a, new CursorData(b.Data, b.Ordem, b.Id)));
        var visiveis = movimentos.Take(consulta.Limite).ToList();
        var proximo = movimentos.Count > consulta.Limite
            ? new CursorData(visiveis[^1].Data, visiveis[^1].Ordem, visiveis[^1].Id).ToString()
            : null;
        return new Extrato(anterior.Confirmado, anterior.Projetado, Correr(visiveis, anterior, hoje), proximo);
    }

    public async Task<Saldos> SaldosAsync(DateOnly? ate, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        return await CalcularSaldosAsync(ate, cancelamento);
    }

    public async Task<Saldos> CalcularSaldosAsync(DateOnly? ate, CancellationToken cancelamento)
    {
        await using var retrato = contexto.Database.CurrentTransaction is null
            ? await contexto.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, cancelamento)
            : null;
        var hoje = await calendario.HojeAsync(cancelamento);
        var limite = ate ?? new DateOnly(hoje.Year, hoje.Month, 1).AddMonths(1).AddDays(-1);
        var legiveis = sessao.ContasLegiveis();
        var contas = await contexto.Contas.AsNoTracking()
            .Where(c => legiveis == null || legiveis.Contains(c.Id))
            .OrderBy(c => c.Id)
            .ToListAsync(cancelamento);
        var somas = await SomarPorContaAsync(Origens(hoje), limite, cancelamento);
        somas.AddRange(await SomarPorContaAsync(Destinos(hoje), limite, cancelamento));
        somas.AddRange((await PreverAsync(cancelamento)).Where(m => m.Data <= limite).Select(m => new SomaConta(m.ContaId, 0, m.Valor)));
        var porConta = somas.ToLookup(s => s.ContaId);
        var saldos = contas.ConvertAll(c => new SaldoConta(
            c.Id,
            c.SaldoInicialCentavos + porConta[c.Id].Sum(s => s.Confirmado),
            c.SaldoInicialCentavos + porConta[c.Id].Sum(s => s.Projetado)));
        var totais = Totalizar(contas, saldos);
        return new Saldos(limite, saldos, totais, await ConsolidarAsync(totais, limite, cancelamento));
    }

    private async Task<TotalConsolidado?> ConsolidarAsync(List<TotalMoeda> totais, DateOnly limite, CancellationToken cancelamento)
    {
        var estrangeiras = totais.Select(t => t.Moeda).Where(m => m != Conta.MoedaPadrao).ToList();
        if (estrangeiras.Count == 0)
        {
            return null;
        }

        var vigentes = contexto.Cambios.AsNoTracking().Where(c => estrangeiras.Contains(c.Moeda) && c.Data <= limite);
        var cambios = await vigentes
            .Where(c => !vigentes.Any(outro => outro.Moeda == c.Moeda && outro.Data > c.Data))
            .ToDictionaryAsync(c => c.Moeda, cancelamento);
        var convertidos = totais
            .Where(t => t.Moeda == Conta.MoedaPadrao || cambios.ContainsKey(t.Moeda))
            .Select(t => cambios.GetValueOrDefault(t.Moeda) is { } cambio
                ? (Confirmado: cambio.Converter(t.ConfirmadoCentavos), Projetado: cambio.Converter(t.ProjetadoCentavos))
                : (Confirmado: t.ConfirmadoCentavos, Projetado: t.ProjetadoCentavos))
            .ToList();
        return new TotalConsolidado(
            convertidos.Sum(c => c.Confirmado),
            convertidos.Sum(c => c.Projetado),
            estrangeiras.Where(m => !cambios.ContainsKey(m)).ToList());
    }

    private static List<TotalMoeda> Totalizar(List<Conta> contas, List<SaldoConta> saldos) =>
        contas.Zip(saldos)
            .Where(par => par.First.IncluirNoTotal && !par.First.Arquivada)
            .GroupBy(par => par.First.Moeda)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new TotalMoeda(g.Key, g.Sum(p => p.Second.ConfirmadoCentavos), g.Sum(p => p.Second.ProjetadoCentavos)))
            .ToList();

    private static List<LinhaExtrato> Correr(List<Movimento> movimentos, Soma anterior, DateOnly hoje)
    {
        var (confirmado, projetado) = (anterior.Confirmado, anterior.Projetado);
        return movimentos.ConvertAll(m =>
        {
            projetado += m.Valor;
            confirmado += m.Confirmado ? m.Valor : 0;
            return new LinhaExtrato(
                m.Id, m.LancamentoId, m.Rev, m.Data, m.DataOriginal, m.Descricao, m.Valor, StatusDe(m, hoje), m.Id == m.LancamentoId, m.CartaoId, confirmado, projetado);
        });
    }

    private static StatusLancamento StatusDe(Movimento movimento, DateOnly hoje) => movimento switch
    {
        { Conciliado: true } => StatusLancamento.Conciliado,
        { Confirmado: true } => StatusLancamento.Confirmado,
        _ => movimento.DataOriginal < hoje ? StatusLancamento.Pendente : StatusLancamento.Agendado,
    };

    private static int Comparar(Movimento a, CursorData b)
    {
        var porData = a.Data.CompareTo(b.Data);
        var porOrdem = porData != 0 ? porData : a.Ordem.CompareTo(b.Ordem);
        return porOrdem != 0
            ? porOrdem
            : a.Id.ToByteArray(true).AsSpan().SequenceCompareTo(b.Id.ToByteArray(true));
    }

    private static IQueryable<Movimento> Depois(IQueryable<Movimento> movimentos, ConsultaExtrato consulta, CursorData? cursor)
    {
        var doPeriodo = movimentos.Where(m => m.Data >= consulta.De && m.Data <= consulta.Ate);
        return cursor is null
            ? doPeriodo
            : doPeriodo.Where(m => m.Data > cursor.Data
                || (m.Data == cursor.Data && (m.Ordem > cursor.Ordem || (m.Ordem == cursor.Ordem && m.Id > cursor.Id))));
    }

    private static Task<List<Movimento>> PrimeirosAsync(IQueryable<Movimento> movimentos, int limite, CancellationToken cancelamento) =>
        movimentos.OrderBy(m => m.Data).ThenBy(m => m.Ordem).ThenBy(m => m.Id).Take(limite + 1).ToListAsync(cancelamento);

    private static async Task<List<SomaConta>> SomarPorContaAsync(
        IQueryable<Movimento> movimentos,
        DateOnly ate,
        CancellationToken cancelamento) =>
        await movimentos
            .Where(m => m.Confirmado || m.Data <= ate)
            .GroupBy(m => m.ContaId)
            .Select(g => new SomaConta(g.Key, g.Sum(m => m.Confirmado ? m.Valor : 0L), g.Sum(m => m.Data <= ate ? m.Valor : 0L)))
            .ToListAsync(cancelamento);

    private async Task<Soma> SaldoAnteriorAsync(
        Conta conta,
        List<Movimento> previstos,
        DateOnly de,
        CursorData? cursor,
        DateOnly hoje,
        CancellationToken cancelamento)
    {
        var previsto = previstos.Where(m => cursor is null ? m.Data < de : Comparar(m, cursor) <= 0).Sum(m => m.Valor);
        var total = new Soma(conta.SaldoInicialCentavos, conta.SaldoInicialCentavos + previsto);
        foreach (var movimentos in new[] { Origens(hoje), Destinos(hoje) })
        {
            var daConta = movimentos.Where(m => m.ContaId == conta.Id);
            var antes = cursor is null
                ? daConta.Where(m => m.Data < de)
                : daConta.Where(m => m.Data < cursor.Data
                    || (m.Data == cursor.Data && (m.Ordem < cursor.Ordem || (m.Ordem == cursor.Ordem && m.Id <= cursor.Id))));
            var soma = await antes
                .GroupBy(m => m.ContaId)
                .Select(g => new Soma(g.Sum(m => m.Confirmado ? m.Valor : 0L), g.Sum(m => m.Valor)))
                .SingleOrDefaultAsync(cancelamento);
            total = new Soma(total.Confirmado + (soma?.Confirmado ?? 0), total.Projetado + (soma?.Projetado ?? 0));
        }

        return total;
    }

    /// <summary>O que ainda não é lançamento mas já se sabe que vai acontecer: faturas e transferências programadas.</summary>
    private async Task<List<Movimento>> PreverAsync(CancellationToken cancelamento) =>
    [
        .. (await quadros.PreverAsync(cancelamento)).SelectMany(p => new[]
        {
            Prever(p, p.Cartao.ContaPagamentoId!.Value, -p.Pagamento.ValorCentavos),
            Prever(p, p.Cartao.Id, p.Pagamento.ValorCentavos),
        }),
        .. (await transferencias.PreverAsync(cancelamento)).SelectMany(t => new[]
        {
            Prever(t, t.ContaOrigemId, -t.ValorCentavos),
            Prever(t, t.ContaDestinoId, t.ValorCentavos),
        }),
    ];

    private static Movimento Prever(TransferenciaPrevista transferencia, Guid contaId, long valor) => new()
    {
        Id = transferencia.Id,
        ContaId = contaId,
        Data = transferencia.Data,
        DataOriginal = transferencia.DataOriginal,
        Ordem = int.MaxValue,
        Descricao = transferencia.Nome,
        Valor = valor,
    };

    private static Movimento Prever(PrevisaoCartao previsao, Guid contaId, long valor) => new()
    {
        Id = previsao.Pagamento.Fatura.FaturaId ?? previsao.Cartao.Id,
        CartaoId = previsao.Cartao.Id,
        ContaId = contaId,
        Data = previsao.Pagamento.Fatura.Vencimento,
        DataOriginal = previsao.Pagamento.Fatura.Vencimento,
        Ordem = int.MaxValue,
        Descricao = $"Fatura {previsao.Cartao.Conta.Nome}",
        Valor = valor,
    };

    private IQueryable<Movimento> Origens(DateOnly hoje) => contexto.Lancamentos.Select(l => new Movimento
    {
        Id = l.Id,
        LancamentoId = l.Id,
        Rev = l.Rev,
        ContaId = l.ContaId,
        Data = l.ConfirmadoEm != null || l.Data > hoje ? l.Data : hoje,
        DataOriginal = l.Data,
        Ordem = l.Ordem,
        Descricao = l.Descricao,
        Valor = l.ValorCentavos,
        Confirmado = l.ConfirmadoEm != null,
        Conciliado = l.ConciliadoEm != null,
    });

    private IQueryable<Movimento> Destinos(DateOnly hoje) =>
        from i in contexto.LancamentoItens
        join l in contexto.Lancamentos on i.LancamentoId equals l.Id
        where i.ContaDestinoId != null
        select new Movimento
        {
            Id = i.Id,
            LancamentoId = l.Id,
            Rev = l.Rev,
            ContaId = i.ContaDestinoId!.Value,
            Data = l.ConfirmadoEm != null || l.Data > hoje ? l.Data : hoje,
            DataOriginal = l.Data,
            Ordem = l.Ordem,
            Descricao = l.Descricao,
            Valor = i.ValorDestinoCentavos!.Value,
            Confirmado = l.ConfirmadoEm != null,
            Conciliado = i.ConciliadoDestinoEm != null,
        };

    private sealed record Soma(long Confirmado, long Projetado);

    private sealed record SomaConta(Guid ContaId, long Confirmado, long Projetado);

    private sealed class Movimento
    {
        public Guid Id { get; init; }

        public Guid? LancamentoId { get; init; }

        public Guid? CartaoId { get; init; }

        public long Rev { get; init; }

        public Guid ContaId { get; init; }

        public DateOnly Data { get; init; }

        public DateOnly DataOriginal { get; init; }

        public int Ordem { get; init; }

        public required string Descricao { get; init; }

        public long Valor { get; init; }

        public bool Confirmado { get; init; }

        public bool Conciliado { get; init; }
    }
}
