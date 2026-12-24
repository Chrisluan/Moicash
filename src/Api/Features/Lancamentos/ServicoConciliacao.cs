using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Lancamentos;

public sealed class ServicoConciliacao(FinancasContexto contexto, SessaoAtual sessao, AcervoLancamentos acervo, TimeProvider relogio)
{
    private const int Maximo = 500;

    public async Task<Conciliacao> ObterAsync(Guid contaId, DateOnly ate, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        var conta = await BuscarContaAsync(contaId, cancelamento);
        var movimentos = Origens(contaId, ate).Concat(Destinos(contaId, ate));
        var conciliado = await movimentos.Where(m => m.Conciliado).SumAsync(m => m.ValorCentavos, cancelamento);
        var abertos = await movimentos.Where(m => !m.Conciliado)
            .OrderBy(m => m.Data).ThenBy(m => m.LancamentoId)
            .Take(Maximo + 1)
            .ToListAsync(cancelamento);
        var itens = abertos.Take(Maximo)
            .GroupBy(m => m.LancamentoId)
            .Select(g => new ItemConciliacao(g.Key, g.First().Rev, g.First().Data, g.First().Descricao, g.Sum(m => m.ValorCentavos)))
            .ToList();
        return new Conciliacao(conta.SaldoInicialCentavos + conciliado, itens, abertos.Count > Maximo);
    }

    public async Task ConciliarAsync(Guid contaId, DadosConciliacaoLote dados, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Escrita);
        await BuscarContaAsync(contaId, cancelamento);
        sessao.ExigirEscritaNaConta(contaId);
        await contexto.ComTravaAsync(
            sessao.Membro.TenantId,
            async () =>
            {
                var revs = dados.Alvos.DistinctBy(a => a.Id).ToDictionary(a => a.Id, a => a.Rev);
                var lancamentos = await acervo.Completos().Where(l => revs.Keys.Contains(l.Id)).ToListAsync(cancelamento);
                if (lancamentos.Count != revs.Count)
                {
                    throw ErroAplicacao.NaoEncontrado();
                }

                foreach (var lancamento in lancamentos)
                {
                    RevEsperada.Conferir(lancamento, revs[lancamento.Id]);
                    lancamento.Conciliar(contaId, relogio.GetUtcNow().UtcDateTime);
                    contexto.Tocar(lancamento);
                }

                return await contexto.SaveChangesAsync(cancelamento);
            },
            cancelamento);
    }

    private async Task<Conta> BuscarContaAsync(Guid contaId, CancellationToken cancelamento)
    {
        var conta = await contexto.Contas.AsNoTracking().SingleOrDefaultAsync(c => c.Id == contaId, cancelamento);
        return conta is not null && sessao.PodeLerConta(contaId) ? conta : throw ErroAplicacao.NaoEncontrado();
    }

    private IQueryable<Movimento> Origens(Guid contaId, DateOnly ate) =>
        from l in contexto.Lancamentos
        where l.ContaId == contaId && l.ConfirmadoEm != null && l.Data <= ate
        select new Movimento
        {
            LancamentoId = l.Id,
            Rev = l.Rev,
            Data = l.Data,
            Descricao = l.Descricao,
            ValorCentavos = l.ValorCentavos,
            Conciliado = l.ConciliadoEm != null,
        };

    private IQueryable<Movimento> Destinos(Guid contaId, DateOnly ate) =>
        from i in contexto.LancamentoItens
        join l in contexto.Lancamentos on i.LancamentoId equals l.Id
        where i.ContaDestinoId == contaId && l.ConfirmadoEm != null && l.Data <= ate
        select new Movimento
        {
            LancamentoId = l.Id,
            Rev = l.Rev,
            Data = l.Data,
            Descricao = l.Descricao,
            ValorCentavos = i.ValorDestinoCentavos!.Value,
            Conciliado = i.ConciliadoDestinoEm != null,
        };

    private sealed class Movimento
    {
        public Guid LancamentoId { get; init; }

        public long Rev { get; init; }

        public DateOnly Data { get; init; }

        public required string Descricao { get; init; }

        public long ValorCentavos { get; init; }

        public bool Conciliado { get; init; }
    }
}
