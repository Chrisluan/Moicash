using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Cartoes;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Cartoes;

public sealed record PrevisaoCartao(Cartao Cartao, PagamentoPrevisto Pagamento);

public sealed class ServicoQuadros(FinancasContexto contexto, SessaoAtual sessao, CalendarioTenant calendario)
{
    public IQueryable<Cartao> Visiveis() =>
        sessao.ContasLegiveis() is { } ids
            ? contexto.Cartoes.Include(c => c.Conta).Where(c => ids.Contains(c.Id))
            : contexto.Cartoes.Include(c => c.Conta);

    public async Task<List<PosicaoFatura>> MontarAsync(Cartao cartao, DateOnly? ate, CancellationToken cancelamento) =>
        (await MontarAsync([cartao], ate, cancelamento))[cartao.Id];

    public async Task<Dictionary<Guid, SituacaoCartao>> SituarAsync(List<Cartao> cartoes, CancellationToken cancelamento)
    {
        var hoje = await calendario.HojeAsync(cancelamento);
        var quadros = await MontarAsync(cartoes, null, cancelamento);
        var abertos = await EmAbertoAsync(cartoes, hoje, cancelamento);
        return cartoes.ToDictionary(c => c.Id, c =>
        {
            var atual = c.Ciclo(hoje);
            var indice = Math.Max(0, quadros[c.Id].FindIndex(f => f.Competencia == atual));
            return new SituacaoCartao(
                abertos[c.Id],
                QuadroFaturas.Disponivel(c, abertos[c.Id], quadros[c.Id][indice]),
                FaturaResumo.Listar(c.Id, quadros[c.Id], atual)[indice]);
        });
    }

    public async Task<List<PrevisaoCartao>> PreverAsync(CancellationToken cancelamento)
    {
        var hoje = await calendario.HojeAsync(cancelamento);
        var cartoes = await Visiveis().AsNoTracking().Where(c => c.ContaPagamentoId != null).ToListAsync(cancelamento);
        var quadros = await MontarAsync(cartoes, null, cancelamento);
        return cartoes.SelectMany(c => QuadroFaturas.Prever(quadros[c.Id], hoje).Select(p => new PrevisaoCartao(c, p))).ToList();
    }

    private async Task<Dictionary<Guid, List<PosicaoFatura>>> MontarAsync(
        List<Cartao> cartoes,
        DateOnly? ate,
        CancellationToken cancelamento)
    {
        if (cartoes.Count == 0)
        {
            return [];
        }

        var hoje = await calendario.HojeAsync(cancelamento);
        var ids = cartoes.ConvertAll(c => c.Id);
        var faturas = await contexto.Faturas.AsNoTracking().Where(f => ids.Contains(f.ContaId)).ToListAsync(cancelamento);
        var somas = await SomarAsync(ids, cancelamento);
        var porCartao = faturas.ToLookup(f => f.ContaId);
        return cartoes.ToDictionary(c => c.Id, c =>
        {
            var atual = c.Ciclo(hoje);
            return QuadroFaturas.Montar(c, porCartao[c.Id], somas, ate > atual ? ate.Value : atual);
        });
    }

    private async Task<Dictionary<Guid, SomaFatura>> SomarAsync(List<Guid> ids, CancellationToken cancelamento)
    {
        var compras = await contexto.Lancamentos
            .Where(l => l.FaturaId != null && ids.Contains(l.ContaId))
            .GroupBy(l => l.FaturaId!.Value)
            .Select(g => new { Id = g.Key, Valor = g.Sum(l => l.ValorCentavos) })
            .ToDictionaryAsync(s => s.Id, s => -s.Valor, cancelamento);
        var pagamentos = await Pagamentos(ids)
            .Where(p => p.FaturaId != null)
            .GroupBy(p => p.FaturaId!.Value)
            .Select(g => new
            {
                Id = g.Key,
                Pago = g.Sum(p => p.Confirmado ? p.Valor : 0L),
                Agendado = g.Sum(p => p.Confirmado ? 0L : p.Valor),
            })
            .ToDictionaryAsync(s => s.Id, cancelamento);
        return compras.Keys.Union(pagamentos.Keys).ToDictionary(
            id => id,
            id => new SomaFatura(
                compras.GetValueOrDefault(id),
                pagamentos.GetValueOrDefault(id)?.Pago ?? 0,
                pagamentos.GetValueOrDefault(id)?.Agendado ?? 0));
    }

    private async Task<Dictionary<Guid, long>> EmAbertoAsync(List<Cartao> cartoes, DateOnly hoje, CancellationToken cancelamento)
    {
        var ids = cartoes.ConvertAll(c => c.Id);
        var compras = await contexto.Lancamentos
            .Where(l => ids.Contains(l.ContaId))
            .Where(l => l.ConfirmadoEm != null || l.Data <= hoje || l.RecorrenciaId == null || l.Recorrencia!.Tipo != TipoRecorrencia.Fixa)
            .GroupBy(l => l.ContaId)
            .Select(g => new { Id = g.Key, Valor = g.Sum(l => l.ValorCentavos) })
            .ToDictionaryAsync(s => s.Id, s => s.Valor, cancelamento);
        var pagos = await Pagamentos(ids)
            .Where(p => p.Confirmado)
            .GroupBy(p => p.CartaoId)
            .Select(g => new { Id = g.Key, Valor = g.Sum(p => p.Valor) })
            .ToDictionaryAsync(s => s.Id, s => s.Valor, cancelamento);
        return cartoes.ToDictionary(
            c => c.Id,
            c => -(c.Conta.SaldoInicialCentavos + compras.GetValueOrDefault(c.Id) + pagos.GetValueOrDefault(c.Id)));
    }

    private IQueryable<PagamentoCartao> Pagamentos(List<Guid> ids) =>
        from i in contexto.LancamentoItens
        join l in contexto.Lancamentos on i.LancamentoId equals l.Id
        where i.ContaDestinoId != null && ids.Contains(i.ContaDestinoId.Value)
        select new PagamentoCartao
        {
            CartaoId = i.ContaDestinoId!.Value,
            FaturaId = l.FaturaId,
            Valor = i.ValorDestinoCentavos!.Value,
            Confirmado = l.ConfirmadoEm != null,
        };

    private sealed class PagamentoCartao
    {
        public Guid CartaoId { get; init; }

        public Guid? FaturaId { get; init; }

        public long Valor { get; init; }

        public bool Confirmado { get; init; }
    }
}
