namespace Dominio.Fiscal;

public sealed record FaixaImposto(decimal Ate, decimal Aliquota, decimal Deduzir);

public sealed record ReducaoMensal(decimal IsentoAte, decimal Maxima, decimal Ate, decimal Constante, decimal Fator);

public sealed record TabelaMensal(
    DateOnly De,
    DateOnly Ate,
    IReadOnlyList<FaixaImposto> Faixas,
    decimal PorDependente,
    decimal DescontoSimplificado,
    ReducaoMensal? Reducao = null)
{
    private static readonly List<FaixaImposto> DesdeMaioDe2025 =
    [
        new(2_428.80m, 0m, 0m),
        new(2_826.65m, 0.075m, 182.16m),
        new(3_751.05m, 0.15m, 394.16m),
        new(4_664.68m, 0.225m, 675.49m),
        new(decimal.MaxValue, 0.275m, 908.73m),
    ];

    private static readonly List<TabelaMensal> Vigencias =
    [
        new(
            new DateOnly(2025, 1, 1),
            new DateOnly(2025, 4, 30),
            [
                new(2_259.20m, 0m, 0m),
                new(2_826.65m, 0.075m, 169.44m),
                new(3_751.05m, 0.15m, 381.44m),
                new(4_664.68m, 0.225m, 662.77m),
                new(decimal.MaxValue, 0.275m, 896.00m),
            ],
            189.59m,
            564.80m),
        new(new DateOnly(2025, 5, 1), new DateOnly(2025, 12, 31), DesdeMaioDe2025, 189.59m, 607.20m),
        new(
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 31),
            DesdeMaioDe2025,
            189.59m,
            607.20m,
            new ReducaoMensal(5_000m, 312.89m, 7_350m, 978.62m, 0.133145m)),
    ];

    public static TabelaMensal? Em(DateOnly data) => Vigencias.Find(t => t.De <= data && data <= t.Ate);

    public decimal Imposto(decimal rendimento, decimal deducoes)
    {
        var baseCalculo = Math.Max(0m, rendimento - deducoes);
        var faixa = Faixas.First(f => baseCalculo <= f.Ate);
        var imposto = Math.Max(0m, Arredondar((baseCalculo * faixa.Aliquota) - faixa.Deduzir));
        return imposto - Math.Min(imposto, Reduzir(rendimento));
    }

    private static decimal Arredondar(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);

    private decimal Reduzir(decimal rendimento)
    {
        if (Reducao is not { } regra || rendimento > regra.Ate)
        {
            return 0m;
        }

        return rendimento <= regra.IsentoAte ? regra.Maxima : Math.Max(0m, Arredondar(regra.Constante - (regra.Fator * rendimento)));
    }
}
