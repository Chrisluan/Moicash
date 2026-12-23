using Api.Features.Cartoes;
using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Relatorios;

public sealed class ServicoPendencias(
    FinancasContexto contexto,
    SessaoAtual sessao,
    CalendarioTenant calendario,
    ServicoQuadros quadros)
{
    public async Task<Pendencias> ListarAsync(ConsultaPendencias consulta, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        var hoje = await calendario.HojeAsync(cancelamento);
        var ate = consulta.Ate ?? Periodo.PrimeiroDia(hoje).AddMonths(1).AddDays(-1);
        var de = consulta.De ?? DateOnly.MinValue;
        var moeda = consulta.Moeda is null ? null : Conta.ValidarMoeda(consulta.Moeda);
        var lancamentos = Consultar(hoje).Where(p => p.Data >= de && p.Data <= ate && (moeda == null || p.Moeda == moeda));
        var faturas = (await PreverFaturasAsync(cancelamento))
            .Where(p => p.Data >= de && p.Data <= ate && (moeda is null || p.Moeda == moeda))
            .ToList();
        var totais = await TotalizarAsync(lancamentos, faturas, cancelamento);
        var cursor = CursorData.Ler(consulta.Cursor);
        if (cursor is not null)
        {
            lancamentos = lancamentos.Where(p => p.Data > cursor.Data || (p.Data == cursor.Data && p.Id > cursor.Id));
            faturas.RemoveAll(p => p.Data < cursor.Data || (p.Data == cursor.Data && Comparar(p.Id, cursor.Id) <= 0));
        }

        var linhas = await lancamentos.OrderBy(p => p.Data).ThenBy(p => p.Id).Take(consulta.Limite + 1).ToListAsync(cancelamento);
        linhas.AddRange(faturas);
        linhas.Sort((a, b) => a.Data != b.Data ? a.Data.CompareTo(b.Data) : Comparar(a.Id, b.Id));
        var visiveis = linhas.Take(consulta.Limite).ToList();
        return new Pendencias(
            ate,
            totais,
            visiveis.ConvertAll(p => new LinhaPendencia(
                p.Id, p.LancamentoId, p.CartaoId, p.Data, p.Vencida, p.Descricao, p.ContaId, p.ContatoId, p.Moeda, p.Valor)),
            linhas.Count > consulta.Limite ? new CursorData(visiveis[^1].Data, 0, visiveis[^1].Id).ToString() : null);
    }

    private static int Comparar(Guid a, Guid b) => a.ToByteArray(true).AsSpan().SequenceCompareTo(b.ToByteArray(true));

    private static async Task<List<TotalPendencias>> TotalizarAsync(
        IQueryable<Pendencia> lancamentos,
        List<Pendencia> faturas,
        CancellationToken cancelamento)
    {
        var somas = await lancamentos
            .GroupBy(p => new { p.Moeda, p.Vencida })
            .Select(g => new SomaPendencia(
                g.Key.Moeda,
                g.Key.Vencida,
                g.Count(),
                g.Sum(p => p.Valor < 0 ? p.Valor : 0L),
                g.Sum(p => p.Valor > 0 ? p.Valor : 0L)))
            .ToListAsync(cancelamento);
        somas.AddRange(faturas.Select(f => new SomaPendencia(f.Moeda, f.Vencida, 1, f.Valor, 0)));
        return somas.GroupBy(s => s.Moeda)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new TotalPendencias(
                g.Key,
                g.Where(s => s.Vencida).Sum(s => s.Quantidade),
                g.Where(s => !s.Vencida).Sum(s => s.Quantidade),
                g.Where(s => s.Vencida).Sum(s => s.Pagar),
                g.Where(s => !s.Vencida).Sum(s => s.Pagar),
                g.Where(s => s.Vencida).Sum(s => s.Receber),
                g.Where(s => !s.Vencida).Sum(s => s.Receber)))
            .ToList();
    }

    private IQueryable<Pendencia> Consultar(DateOnly hoje)
    {
        var legiveis = sessao.ContasLegiveis();
        return from l in contexto.Lancamentos
               join c in contexto.Contas on l.ContaId equals c.Id
               where l.ConfirmadoEm == null
                   && c.Tipo != TipoConta.Cartao
                   && (legiveis == null || legiveis.Contains(c.Id))
                   && (l.FaturaId != null || l.Itens.Any(i => i.Tipo != TipoItem.Transferencia))
               select new Pendencia
               {
                   Id = l.Id,
                   LancamentoId = l.Id,
                   Data = l.DataPrevista,
                   Vencida = l.DataPrevista < hoje,
                   Descricao = l.Descricao,
                   ContaId = l.ContaId,
                   ContatoId = l.ContatoId,
                   Moeda = c.Moeda,
                   Valor = l.ValorCentavos,
               };
    }

    private async Task<List<Pendencia>> PreverFaturasAsync(CancellationToken cancelamento) =>
        (await quadros.PreverAsync(cancelamento))
            .Where(p => sessao.PodeLerConta(p.Cartao.ContaPagamentoId!.Value))
            .Select(p => new Pendencia
            {
                Id = p.Pagamento.Fatura.FaturaId ?? p.Cartao.Id,
                CartaoId = p.Cartao.Id,
                Data = p.Pagamento.Fatura.Vencimento,
                Descricao = $"Fatura {p.Cartao.Conta.Nome}",
                ContaId = p.Cartao.ContaPagamentoId!.Value,
                Moeda = p.Cartao.Conta.Moeda,
                Valor = -p.Pagamento.ValorCentavos,
            })
            .ToList();

    private sealed record SomaPendencia(string Moeda, bool Vencida, int Quantidade, long Pagar, long Receber);

    private sealed class Pendencia
    {
        public Guid Id { get; init; }

        public Guid? LancamentoId { get; init; }

        public Guid? CartaoId { get; init; }

        public DateOnly Data { get; init; }

        public bool Vencida { get; init; }

        public required string Descricao { get; init; }

        public Guid ContaId { get; init; }

        public Guid? ContatoId { get; init; }

        public required string Moeda { get; init; }

        public long Valor { get; init; }
    }
}
