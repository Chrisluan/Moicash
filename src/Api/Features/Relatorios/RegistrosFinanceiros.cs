using Api.Infra.Seguranca;
using Dados;
using Dominio.Cadastros;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Relatorios;

public sealed record FiltroRegistros(Periodo Periodo, Regime Regime, string Moeda, bool SomenteConfirmados = false);

public sealed record Realizado(long Confirmado, long Projetado)
{
    public Realizado Invertido() => new(-Confirmado, -Projetado);
}

public sealed class SomaMensal
{
    public Guid? Chave { get; init; }

    public int Ano { get; init; }

    public int Mes { get; init; }

    public long Receitas { get; init; }

    public long Despesas { get; init; }

    public long ReceitasConfirmadas { get; init; }

    public long DespesasConfirmadas { get; init; }

    public DateOnly PrimeiroDia => new(Ano, Mes, 1);
}

public sealed class RegistroFinanceiro
{
    public Guid ItemId { get; init; }

    public Guid LancamentoId { get; init; }

    public DateOnly Data { get; init; }

    public required string Descricao { get; init; }

    public TipoItem Tipo { get; init; }

    public long Valor { get; init; }

    public bool Confirmado { get; init; }

    public Guid ContaId { get; init; }

    public Guid? CategoriaId { get; init; }

    public Guid? CentroId { get; init; }

    public Guid? ProjetoId { get; init; }

    public Guid? ContatoId { get; init; }
}

public sealed class RegistroAgrupado
{
    public required RegistroFinanceiro Registro { get; init; }

    public Guid? Chave { get; init; }
}

public sealed class RegistrosFinanceiros(FinancasContexto contexto, SessaoAtual sessao)
{
    public IQueryable<RegistroAgrupado> Agrupar(FiltroRegistros filtro, Agrupamento? agrupar) =>
        Agrupar(
            Consultar(filtro.Regime, filtro.Moeda)
                .Where(r => r.Data >= filtro.Periodo.De && r.Data <= filtro.Periodo.Ate)
                .Where(r => !filtro.SomenteConfirmados || r.Confirmado),
            agrupar);

    public Task<List<SomaMensal>> SomarPorMesAsync(
        FiltroRegistros filtro,
        Agrupamento? agrupar,
        CancellationToken cancelamento) => SomarPorMesAsync(Agrupar(filtro, agrupar), cancelamento);

    public Task<List<SomaMensal>> SomarProjetoAsync(string moeda, Guid projetoId, CancellationToken cancelamento) =>
        SomarPorMesAsync(Agrupar(Consultar(Regime.Competencia, moeda).Where(r => r.ProjetoId == projetoId), null), cancelamento);

    public async Task<Realizado> InvestidoAsync(
        string moeda,
        Periodo periodo,
        HashSet<DateOnly> meses,
        CancellationToken cancelamento)
    {
        var legiveis = sessao.ContasLegiveis();
        var investimentos = await contexto.Contas
            .Where(c => c.Tipo == TipoConta.Investimento && c.Moeda == moeda && (legiveis == null || legiveis.Contains(c.Id)))
            .Select(c => c.Id)
            .ToListAsync(cancelamento);
        var transferencias =
            from i in contexto.LancamentoItens
            join l in contexto.Lancamentos on i.LancamentoId equals l.Id
            where i.ContaDestinoId != null && l.DataCompetencia >= periodo.De && l.DataCompetencia <= periodo.Ate
            select new { Item = i, l.ContaId, l.DataCompetencia, Confirmado = l.ConfirmadoEm != null };
        var somas = await transferencias
            .Where(t => investimentos.Contains(t.Item.ContaDestinoId!.Value) != investimentos.Contains(t.ContaId))
            .Select(t => new
            {
                t.DataCompetencia.Year,
                t.DataCompetencia.Month,
                t.Confirmado,
                Valor = investimentos.Contains(t.ContaId) ? t.Item.ValorCentavos : t.Item.ValorDestinoCentavos!.Value,
            })
            .GroupBy(t => new { t.Year, t.Month })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                Confirmado = g.Sum(t => t.Confirmado ? t.Valor : 0L),
                Projetado = g.Sum(t => t.Valor),
            })
            .ToListAsync(cancelamento);
        var doPeriodo = somas.Where(s => meses.Contains(new DateOnly(s.Year, s.Month, 1))).ToList();
        return new Realizado(doPeriodo.Sum(s => s.Confirmado), doPeriodo.Sum(s => s.Projetado));
    }

    private static Task<List<SomaMensal>> SomarPorMesAsync(IQueryable<RegistroAgrupado> registros, CancellationToken cancelamento) =>
        registros
            .GroupBy(r => new { r.Chave, r.Registro.Data.Year, r.Registro.Data.Month })
            .Select(g => new SomaMensal
            {
                Chave = g.Key.Chave,
                Ano = g.Key.Year,
                Mes = g.Key.Month,
                Receitas = g.Sum(r => r.Registro.Tipo == TipoItem.Receita ? r.Registro.Valor : 0L),
                Despesas = g.Sum(r => r.Registro.Tipo == TipoItem.Despesa ? r.Registro.Valor : 0L),
                ReceitasConfirmadas = g.Sum(r => r.Registro.Tipo == TipoItem.Receita && r.Registro.Confirmado ? r.Registro.Valor : 0L),
                DespesasConfirmadas = g.Sum(r => r.Registro.Tipo == TipoItem.Despesa && r.Registro.Confirmado ? r.Registro.Valor : 0L),
            })
            .ToListAsync(cancelamento);

    private IQueryable<RegistroAgrupado> Agrupar(IQueryable<RegistroFinanceiro> registros, Agrupamento? agrupar) => agrupar switch
    {
        Agrupamento.Categoria => registros.Select(r => new RegistroAgrupado { Registro = r, Chave = r.CategoriaId }),
        Agrupamento.Centro => registros.Select(r => new RegistroAgrupado { Registro = r, Chave = r.CentroId }),
        Agrupamento.Projeto => registros.Select(r => new RegistroAgrupado { Registro = r, Chave = r.ProjetoId }),
        Agrupamento.Contato => registros.Select(r => new RegistroAgrupado { Registro = r, Chave = r.ContatoId }),
        Agrupamento.Conta => registros.Select(r => new RegistroAgrupado { Registro = r, Chave = r.ContaId }),
        Agrupamento.Tag =>
            from r in registros
            join t in contexto.LancamentoTags on r.LancamentoId equals t.LancamentoId into tags
            from t in tags.DefaultIfEmpty()
            select new RegistroAgrupado { Registro = r, Chave = t == null ? null : t.TagId },
        _ => registros.Select(r => new RegistroAgrupado { Registro = r, Chave = null }),
    };

    private IQueryable<RegistroFinanceiro> Consultar(Regime regime, string moeda)
    {
        var legiveis = sessao.ContasLegiveis();
        var itens =
            from i in contexto.LancamentoItens
            join l in contexto.Lancamentos on i.LancamentoId equals l.Id
            join c in contexto.Contas on l.ContaId equals c.Id
            where i.Tipo != TipoItem.Transferencia && c.Moeda == moeda && (legiveis == null || legiveis.Contains(c.Id))
            select new { Item = i, Lancamento = l };
        return regime == Regime.Competencia
            ? itens.Select(x => new RegistroFinanceiro
            {
                ItemId = x.Item.Id,
                LancamentoId = x.Lancamento.Id,
                Data = x.Lancamento.DataCompetencia,
                Descricao = x.Lancamento.Descricao,
                Tipo = x.Item.Tipo,
                Valor = x.Item.ValorCentavos,
                Confirmado = x.Lancamento.ConfirmadoEm != null,
                ContaId = x.Lancamento.ContaId,
                CategoriaId = x.Item.CategoriaId,
                CentroId = x.Item.CentroId,
                ProjetoId = x.Item.ProjetoId,
                ContatoId = x.Lancamento.ContatoId,
            })
            : itens.Select(x => new RegistroFinanceiro
            {
                ItemId = x.Item.Id,
                LancamentoId = x.Lancamento.Id,
                Data = x.Lancamento.Fatura != null && x.Lancamento.Fatura.ContaId == x.Lancamento.ContaId
                    ? x.Lancamento.Fatura.Vencimento
                    : x.Lancamento.Data,
                Descricao = x.Lancamento.Descricao,
                Tipo = x.Item.Tipo,
                Valor = x.Item.ValorCentavos,
                Confirmado = x.Lancamento.ConfirmadoEm != null,
                ContaId = x.Lancamento.ContaId,
                CategoriaId = x.Item.CategoriaId,
                CentroId = x.Item.CentroId,
                ProjetoId = x.Item.ProjetoId,
                ContatoId = x.Lancamento.ContatoId,
            });
    }
}
