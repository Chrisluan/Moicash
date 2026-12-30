using Api.Features.Cartoes;
using Api.Features.Lancamentos;
using Api.Features.Transferencias;
using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Relatorios;

public sealed class ServicoFluxo(
    FinancasContexto contexto,
    SessaoAtual sessao,
    CalendarioTenant calendario,
    ServicoExtrato extrato,
    ServicoQuadros quadros,
    PrevisaoTransferencias transferencias)
{
    private const int DiasObservados = 90;
    private const int MinimoDiasObservados = 30;
    private const int DiasDeReserva = 7;

    public async Task<FluxoCaixa> CalcularAsync(DateOnly de, DateOnly ate, string moeda, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        var periodo = Periodo.Validar(de, ate);
        var valida = Conta.ValidarMoeda(moeda);
        await using var retrato = await contexto.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead, cancelamento);
        var contas = await ContasDeCaixaAsync(valida, cancelamento);
        var inicial = await SaldoAntesAsync(de, contas, cancelamento);
        var somas = await SomarAsync(periodo, contas, cancelamento);
        var saldo = inicial;
        var meses = periodo.PorMes().ConvertAll(mes =>
        {
            var doMes = somas.Where(s => s.Data.Year == mes.Year && s.Data.Month == mes.Month).ToList();
            saldo += doMes.Sum(s => s.Total);
            return new MesFluxo(
                mes,
                doMes.Sum(s => s.Receitas),
                doMes.Sum(s => s.Despesas),
                doMes.Sum(s => s.Faturas),
                doMes.Sum(s => s.Outras),
                saldo);
        });
        return new FluxoCaixa(valida, inicial, saldo, meses);
    }

    public async Task<FluxoDiario> CalcularPorDiaAsync(
        DateOnly de,
        DateOnly ate,
        string moeda,
        Guid[]? escolhidas,
        CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        var periodo = Periodo.Dias(de, ate);
        var valida = Conta.ValidarMoeda(moeda);
        await using var retrato = await contexto.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead, cancelamento);
        var hoje = await calendario.HojeAsync(cancelamento);
        var contas = await ContasDeCaixaAsync(valida, cancelamento, escolhidas);
        var inicial = await SaldoAntesAsync(de, contas, cancelamento);
        var porDia = (await SomarAsync(periodo, contas, cancelamento)).ToLookup(s => s.Data, s => s.Total);
        var minimo = await MinimoAsync(hoje, contas, cancelamento);
        var saldo = inicial;
        var dias = new List<DiaFluxo>();
        for (var dia = de; dia <= ate; dia = dia.AddDays(1))
        {
            var movimento = porDia[dia].Sum();
            saldo += movimento;
            dias.Add(new DiaFluxo(dia, movimento, saldo));
        }

        return new FluxoDiario(valida, hoje, minimo, inicial, saldo, dias);
    }

    /// <summary>Saldo previsto no fim de cada dia, de hoje até a data, e a reserva mínima das contas.</summary>
    internal async Task<(List<long> Saldos, long ReservaCentavos)> ProjetarCaixaAsync(
        DateOnly hoje,
        DateOnly ate,
        List<Guid> contas,
        CancellationToken cancelamento)
    {
        var saldo = await SaldoAntesAsync(hoje, contas, cancelamento);
        var porDia = (await SomarAsync(new Periodo(hoje, ate), contas, cancelamento)).ToLookup(s => s.Data, s => s.Total);
        var saldos = new List<long>();
        for (var dia = hoje; dia <= ate; dia = dia.AddDays(1))
        {
            saldo += porDia[dia].Sum();
            saldos.Add(saldo);
        }

        return (saldos, await MinimoAsync(hoje, contas, cancelamento));
    }

    private async Task<long> MinimoAsync(DateOnly hoje, List<Guid> contas, CancellationToken cancelamento)
    {
        var observado = new Periodo(hoje.AddDays(-DiasObservados), hoje.AddDays(-1));
        var saidas = (await SomarAsync(observado, contas, cancelamento)).Where(s => s.Saidas < 0).ToList();
        if (saidas.Count == 0)
        {
            return 0;
        }

        var dias = Math.Max(MinimoDiasObservados, hoje.DayNumber - saidas.Min(s => s.Data).DayNumber);
        return -saidas.Sum(s => s.Saidas) * DiasDeReserva / dias;
    }

    private async Task<long> SaldoAntesAsync(DateOnly data, List<Guid> contas, CancellationToken cancelamento) =>
        (await extrato.CalcularSaldosAsync(data.AddDays(-1), cancelamento)).Contas
            .Where(s => contas.Contains(s.ContaId))
            .Sum(s => s.ProjetadoCentavos);

    /// <summary>Sem escolha, valem as contas que entram no total; com escolha, só as indicadas.</summary>
    private async Task<List<Guid>> ContasDeCaixaAsync(string moeda, CancellationToken cancelamento, Guid[]? escolhidas = null)
    {
        var legiveis = sessao.ContasLegiveis();
        return await contexto.Contas
            .Where(c => c.Moeda == moeda && !c.Arquivada && c.Tipo != TipoConta.Cartao)
            .Where(c => escolhidas == null || escolhidas.Length == 0 ? c.IncluirNoTotal : escolhidas.Contains(c.Id))
            .Where(c => legiveis == null || legiveis.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(cancelamento);
    }

    private async Task<List<SomaFluxo>> SomarAsync(Periodo periodo, List<Guid> contas, CancellationToken cancelamento)
    {
        var hoje = await calendario.HojeAsync(cancelamento);
        var cartoes = contexto.Contas.Where(c => c.Tipo == TipoConta.Cartao).Select(c => c.Id);
        var movimentos =
            from i in contexto.LancamentoItens
            join l in contexto.Lancamentos on i.LancamentoId equals l.Id
            select new { Item = i, l.ContaId, Data = l.ConfirmadoEm != null || l.Data > hoje ? l.Data : hoje };
        var doPeriodo = movimentos.Where(m => m.Data >= periodo.De && m.Data <= periodo.Ate);
        var saidas = await doPeriodo
            .Where(m => contas.Contains(m.ContaId))
            .Select(m => new Movimento
            {
                Data = m.Data,
                Tipo = m.Item.Tipo,
                Valor = m.Item.ValorCentavos,
                ComCartao = m.Item.ContaDestinoId != null && cartoes.Contains(m.Item.ContaDestinoId.Value),
            })
            .GroupBy(m => m.Data)
            .Select(g => new SomaFluxo
            {
                Data = g.Key,
                Receitas = g.Sum(m => m.Tipo == TipoItem.Receita ? m.Valor : 0L),
                Despesas = g.Sum(m => m.Tipo == TipoItem.Despesa ? m.Valor : 0L),
                Faturas = g.Sum(m => m.Tipo == TipoItem.Transferencia && m.ComCartao ? m.Valor : 0L),
                Outras = g.Sum(m => m.Tipo == TipoItem.Transferencia && !m.ComCartao ? m.Valor : 0L),
            })
            .ToListAsync(cancelamento);
        var entradas = await doPeriodo
            .Where(m => m.Item.ContaDestinoId != null && contas.Contains(m.Item.ContaDestinoId.Value))
            .GroupBy(m => m.Data)
            .Select(g => new SomaFluxo { Data = g.Key, Outras = g.Sum(m => m.Item.ValorDestinoCentavos!.Value) })
            .ToListAsync(cancelamento);
        var previstas = (await quadros.PreverAsync(cancelamento))
            .Where(p => contas.Contains(p.Cartao.ContaPagamentoId!.Value))
            .Where(p => p.Pagamento.Fatura.Vencimento >= periodo.De && p.Pagamento.Fatura.Vencimento <= periodo.Ate)
            .Select(p => new SomaFluxo
            {
                Data = p.Pagamento.Fatura.Vencimento,
                Faturas = -p.Pagamento.ValorCentavos,
            });
        var programadas = (await transferencias.PreverAsync(cancelamento))
            .Where(t => t.Data >= periodo.De && t.Data <= periodo.Ate)
            .Select(t => new SomaFluxo
            {
                Data = t.Data,
                Outras = (contas.Contains(t.ContaDestinoId) ? t.ValorCentavos : 0)
                    - (contas.Contains(t.ContaOrigemId) ? t.ValorCentavos : 0),
            });
        return [.. saidas, .. entradas, .. previstas, .. programadas];
    }

    private sealed class Movimento
    {
        public DateOnly Data { get; init; }

        public TipoItem Tipo { get; init; }

        public long Valor { get; init; }

        public bool ComCartao { get; init; }
    }

    private sealed class SomaFluxo
    {
        public DateOnly Data { get; init; }

        public long Receitas { get; init; }

        public long Despesas { get; init; }

        public long Faturas { get; init; }

        public long Outras { get; init; }

        public long Saidas => Despesas + Faturas;

        public long Total => Receitas + Despesas + Faturas + Outras;
    }
}
