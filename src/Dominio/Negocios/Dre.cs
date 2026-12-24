using Dominio.Cadastros;
using Dominio.Comum;

namespace Dominio.Negocios;

public enum GrupoDre
{
    ReceitaBruta,
    DeducoesReceita,
    Custos,
    DespesasOperacionais,
    ReceitasFinanceiras,
    DespesasFinanceiras,
    TributosLucro,
    ForaDoResultado,
}

public enum AtividadeCaixa
{
    Operacional,
    Investimento,
    Financiamento,
}

public enum TipoLinhaDre
{
    Grupo,
    Categoria,
    Resultado,
}

public sealed record ParcelaDre(GrupoDre Grupo, string Nome, IReadOnlyList<long> PorMesCentavos);

public sealed record LinhaDre(TipoLinhaDre Tipo, string Nome, IReadOnlyList<long> PorMesCentavos, long TotalCentavos)
{
    public static LinhaDre De(TipoLinhaDre tipo, string nome, IReadOnlyList<long> porMes) => new(tipo, nome, porMes, porMes.Sum());
}

public sealed record Dre(
    IReadOnlyList<LinhaDre> Linhas,
    long ReceitaLiquidaCentavos,
    long LucroBrutoCentavos,
    long ResultadoOperacionalCentavos,
    long ResultadoLiquidoCentavos);

public static class CalculoDre
{
    private static readonly (GrupoDre Grupo, string Nome, string? Resultado)[] Estrutura =
    [
        (GrupoDre.ReceitaBruta, "Receita bruta", null),
        (GrupoDre.DeducoesReceita, "Deduções da receita", "Receita líquida"),
        (GrupoDre.Custos, "Custos", "Lucro bruto"),
        (GrupoDre.DespesasOperacionais, "Despesas operacionais", "Resultado operacional"),
        (GrupoDre.ReceitasFinanceiras, "Receitas financeiras", null),
        (GrupoDre.DespesasFinanceiras, "Despesas financeiras", "Resultado antes dos tributos sobre o lucro"),
        (GrupoDre.TributosLucro, "Tributos sobre o lucro", "Resultado líquido"),
        (GrupoDre.ForaDoResultado, "Fora do resultado", null),
    ];

    public static void ExigirCombinar(GrupoDre? grupo, TipoCategoria tipo)
    {
        var combina = grupo switch
        {
            GrupoDre.ReceitaBruta or GrupoDre.ReceitasFinanceiras => tipo == TipoCategoria.Receita,
            null or GrupoDre.ForaDoResultado => true,
            _ => tipo == TipoCategoria.Despesa,
        };
        if (!combina)
        {
            throw ErroAplicacao.Invalido("grupo_invalido", "Este grupo não combina com o tipo da categoria");
        }
    }

    public static GrupoDre Padrao(TipoCategoria tipo) =>
        tipo == TipoCategoria.Receita ? GrupoDre.ReceitaBruta : GrupoDre.DespesasOperacionais;

    public static Dre Montar(int meses, IReadOnlyCollection<ParcelaDre> parcelas)
    {
        var porGrupo = parcelas.ToLookup(p => p.Grupo);
        var linhas = new List<LinhaDre>();
        var totais = new Dictionary<string, long>();
        var acumulado = new long[meses];
        foreach (var (grupo, nome, resultado) in Estrutura)
        {
            var doGrupo = porGrupo[grupo].Where(p => p.PorMesCentavos.Any(v => v != 0)).ToList();
            var soma = Enumerable.Range(0, meses).Select(m => doGrupo.Sum(p => p.PorMesCentavos[m])).ToArray();
            if (grupo != GrupoDre.ForaDoResultado || doGrupo.Count > 0)
            {
                linhas.Add(LinhaDre.De(TipoLinhaDre.Grupo, nome, soma));
                linhas.AddRange(doGrupo
                    .Select(p => LinhaDre.De(TipoLinhaDre.Categoria, p.Nome, p.PorMesCentavos))
                    .OrderByDescending(l => Math.Abs(l.TotalCentavos)));
            }

            acumulado = acumulado.Zip(soma, (a, b) => a + b).ToArray();
            if (resultado is not null)
            {
                linhas.Add(LinhaDre.De(TipoLinhaDre.Resultado, resultado, acumulado));
                totais[resultado] = acumulado.Sum();
            }
        }

        return new Dre(linhas, totais["Receita líquida"], totais["Lucro bruto"], totais["Resultado operacional"], totais["Resultado líquido"]);
    }

    public static T? Herdar<T>(Guid? categoriaId, IReadOnlyDictionary<Guid, Categoria> categorias, Func<Categoria, T?> ler)
        where T : struct
    {
        for (var atual = categoriaId; atual is { } id && categorias.TryGetValue(id, out var categoria); atual = categoria.PaiId)
        {
            if (ler(categoria) is { } valor)
            {
                return valor;
            }
        }

        return null;
    }
}
