using Api.Features.Cartoes;
using Api.Features.Lancamentos;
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
    ServicoQuadros quadros)
{
    public async Task<FluxoCaixa> CalcularAsync(DateOnly de, DateOnly ate, string moeda, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        var periodo = Periodo.Validar(de, ate);
        var valida = Conta.ValidarMoeda(moeda);
        await using var retrato = await contexto.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead, cancelamento);
        var saldos = await extrato.CalcularSaldosAsync(de.AddDays(-1), cancelamento);
        var contas = await ContasDeCaixaAsync(valida, cancelamento);
        var inicial = saldos.Contas.Where(s => contas.Contains(s.ContaId)).Sum(s => s.ProjetadoCentavos);
        var somas = await SomarAsync(periodo, contas, cancelamento);
        var saldo = inicial;
        var meses = periodo.PorMes().ConvertAll(mes =>
        {
            var doMes = somas.Where(s => s.Ano == mes.Year && s.Mes == mes.Month).ToList();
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

    private async Task<List<Guid>> ContasDeCaixaAsync(string moeda, CancellationToken cancelamento)
    {
        var legiveis = sessao.ContasLegiveis();
        return await contexto.Contas
            .Where(c => c.Moeda == moeda && c.IncluirNoTotal && !c.Arquivada && c.Tipo != TipoConta.Cartao)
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
            .GroupBy(m => new { m.Data.Year, m.Data.Month })
            .Select(g => new SomaFluxo
            {
                Ano = g.Key.Year,
                Mes = g.Key.Month,
                Receitas = g.Sum(m => m.Tipo == TipoItem.Receita ? m.Valor : 0L),
                Despesas = g.Sum(m => m.Tipo == TipoItem.Despesa ? m.Valor : 0L),
                Faturas = g.Sum(m => m.Tipo == TipoItem.Transferencia && m.ComCartao ? m.Valor : 0L),
                Outras = g.Sum(m => m.Tipo == TipoItem.Transferencia && !m.ComCartao ? m.Valor : 0L),
            })
            .ToListAsync(cancelamento);
        var entradas = await doPeriodo
            .Where(m => m.Item.ContaDestinoId != null && contas.Contains(m.Item.ContaDestinoId.Value))
            .GroupBy(m => new { m.Data.Year, m.Data.Month })
            .Select(g => new SomaFluxo { Ano = g.Key.Year, Mes = g.Key.Month, Outras = g.Sum(m => m.Item.ValorDestinoCentavos!.Value) })
            .ToListAsync(cancelamento);
        var previstas = (await quadros.PreverAsync(cancelamento))
            .Where(p => contas.Contains(p.Cartao.ContaPagamentoId!.Value))
            .Where(p => p.Pagamento.Fatura.Vencimento >= periodo.De && p.Pagamento.Fatura.Vencimento <= periodo.Ate)
            .Select(p => new SomaFluxo
            {
                Ano = p.Pagamento.Fatura.Vencimento.Year,
                Mes = p.Pagamento.Fatura.Vencimento.Month,
                Faturas = -p.Pagamento.ValorCentavos,
            });
        return [.. saidas, .. entradas, .. previstas];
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
        public int Ano { get; init; }

        public int Mes { get; init; }

        public long Receitas { get; init; }

        public long Despesas { get; init; }

        public long Faturas { get; init; }

        public long Outras { get; init; }

        public long Total => Receitas + Despesas + Faturas + Outras;
    }
}
