using Api.Features.Cadastros;
using Api.Features.Relatorios;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Metas;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Metas;

public sealed record AcompanhamentoMeta(
    Guid Id,
    string Nome,
    TipoMeta Tipo,
    bool Teto,
    string Moeda,
    long PlanejadoCentavos,
    long ConfirmadoCentavos,
    long ProjetadoCentavos);

public sealed class ServicoAcompanhamento(
    FinancasContexto contexto,
    SessaoAtual sessao,
    RegistrosFinanceiros registros,
    ServicoCategorias categorias)
{
    private readonly Dictionary<(string Moeda, Agrupamento? Agrupar), List<SomaMensal>> mensais = [];

    public async Task<List<AcompanhamentoMeta>> AcompanharAsync(DateOnly de, DateOnly ate, CancellationToken cancelamento)
    {
        if (sessao.Nivel(Modulo.Relatorios) < NivelAcesso.Leitura)
        {
            sessao.Exigir(Modulo.Metas, NivelAcesso.Leitura);
        }

        var periodo = Periodo.Meses(de, ate);
        var metas = await contexto.Metas.AsNoTracking()
            .Where(m => !m.Arquivada && m.Inicio <= periodo.Ate && (m.Fim == null || m.Fim >= periodo.De))
            .OrderBy(m => m.Tipo).ThenBy(m => m.Nome)
            .ToListAsync(cancelamento);
        var acompanhadas = new List<AcompanhamentoMeta>();
        foreach (var meta in metas)
        {
            acompanhadas.Add(await AcompanharAsync(meta, periodo, cancelamento));
        }

        return acompanhadas;
    }

    private async Task<AcompanhamentoMeta> AcompanharAsync(Meta meta, Periodo periodo, CancellationToken cancelamento)
    {
        var meses = periodo.PorMes().Where(meta.ValeEm).ToHashSet();
        var (teto, realizado) = meta.Tipo switch
        {
            TipoMeta.Categoria => await PorCategoriaAsync(meta, periodo, meses, cancelamento),
            TipoMeta.Centro => await PorCentroAsync(meta, periodo, meses, cancelamento),
            TipoMeta.Projeto => (true, Despesas(await registros.SomarProjetoAsync(meta.Moeda, meta.ProjetoId!.Value, cancelamento))),
            TipoMeta.Investimento => (false, await registros.InvestidoAsync(meta.Moeda, periodo, meses, cancelamento)),
            _ => (false, Resultado(await DoPeriodoAsync(meta.Moeda, null, periodo, meses, cancelamento))),
        };
        var planejado = meta.Tipo == TipoMeta.Projeto ? meta.ValorCentavos : meta.ValorCentavos * meses.Count;
        return new AcompanhamentoMeta(
            meta.Id, meta.Nome, meta.Tipo, teto, meta.Moeda, planejado, realizado.Confirmado, realizado.Projetado);
    }

    private async Task<(bool Teto, Realizado Valor)> PorCategoriaAsync(
        Meta meta,
        Periodo periodo,
        HashSet<DateOnly> meses,
        CancellationToken cancelamento)
    {
        var ids = Categoria.ComDescendentes(meta.CategoriaId!.Value, await categorias.PaisAsync(cancelamento));
        var receita = await contexto.Categorias.AnyAsync(
            c => c.Id == meta.CategoriaId && c.Tipo == TipoCategoria.Receita, cancelamento);
        var somas = (await DoPeriodoAsync(meta.Moeda, Agrupamento.Categoria, periodo, meses, cancelamento))
            .Where(s => s.Chave is { } chave && ids.Contains(chave)).ToList();
        return receita ? (false, Resultado(somas)) : (true, Resultado(somas).Invertido());
    }

    private async Task<(bool Teto, Realizado Valor)> PorCentroAsync(
        Meta meta,
        Periodo periodo,
        HashSet<DateOnly> meses,
        CancellationToken cancelamento)
    {
        var lucro = await contexto.Centros.AnyAsync(c => c.Id == meta.CentroId && c.Tipo == TipoCentro.Lucro, cancelamento);
        var somas = (await DoPeriodoAsync(meta.Moeda, Agrupamento.Centro, periodo, meses, cancelamento))
            .Where(s => s.Chave == meta.CentroId).ToList();
        return lucro ? (false, Resultado(somas)) : (true, Despesas(somas));
    }

    private async Task<List<SomaMensal>> DoPeriodoAsync(
        string moeda,
        Agrupamento? agrupar,
        Periodo periodo,
        HashSet<DateOnly> meses,
        CancellationToken cancelamento)
    {
        if (!mensais.TryGetValue((moeda, agrupar), out var somas))
        {
            somas = await registros.SomarPorMesAsync(
                new FiltroRegistros(periodo, Regime.Competencia, moeda), agrupar, cancelamento);
            mensais[(moeda, agrupar)] = somas;
        }

        return somas.Where(s => meses.Contains(s.PrimeiroDia)).ToList();
    }

    private static Realizado Resultado(IReadOnlyCollection<SomaMensal> somas) => new(
        somas.Sum(s => s.ReceitasConfirmadas + s.DespesasConfirmadas),
        somas.Sum(s => s.Receitas + s.Despesas));

    private static Realizado Despesas(IReadOnlyCollection<SomaMensal> somas) => new(
        -somas.Sum(s => s.DespesasConfirmadas),
        -somas.Sum(s => s.Despesas));
}
