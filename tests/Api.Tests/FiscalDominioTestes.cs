using Dominio.Fiscal;
using Dominio.Recibos;

namespace Api.Tests;

public sealed class FiscalDominioTestes
{
    private static readonly DateOnly Janeiro = new(2026, 1, 1);

    [Theory]
    [InlineData(4_500, 607.20, 0)]
    [InlineData(6_000, 607.20, 394.54)]
    [InlineData(5_000, 607.20, 0)]
    [InlineData(7_350, 607.20, 945.54)]
    [InlineData(10_000, 607.20, 1_674.29)]
    public void ImpostoDe2026SegueOsExemplosDaReceita(decimal rendimento, decimal deducoes, decimal esperado) =>
        Assert.Equal(esperado, TabelaMensal.Em(Janeiro)!.Imposto(rendimento, deducoes));

    [Theory]
    [InlineData("2025-04-01", 3_000, 68.56)]
    [InlineData("2025-05-01", 3_000, 55.84)]
    [InlineData("2025-04-01", 2_259.20, 0)]
    [InlineData("2025-05-01", 2_428.80, 0)]
    public void TabelaMudaComAVigencia(string mes, decimal baseCalculo, decimal esperado) =>
        Assert.Equal(esperado, TabelaMensal.Em(DateOnly.Parse(mes, System.Globalization.CultureInfo.InvariantCulture))!.Imposto(baseCalculo, 0));

    [Fact]
    public void AnoSemTabelaNaoInventaImposto()
    {
        Assert.Null(TabelaMensal.Em(new DateOnly(2027, 1, 1)));
        var meses = CarneLeao.Apurar(2027, 0, [new(new DateOnly(2027, 1, 1), 900_000, 0, 0, 0)]);
        Assert.Null(meses[0].ImpostoCentavos);
    }

    [Fact]
    public void LivroCaixaPassaOExcessoAteDezembro()
    {
        var meses = CarneLeao.Apurar(
            2026,
            0,
            [
                new(Janeiro, 200_000, 500_000, 0, 0),
                new(Janeiro.AddMonths(1), 1_000_000, 100_000, 0, 0),
            ]);

        Assert.Equal(200_000, meses[0].LivroCaixaUsadoCentavos);
        Assert.Equal(300_000, meses[0].LivroCaixaASomarCentavos);
        Assert.Equal(400_000, meses[1].LivroCaixaUsadoCentavos);
        Assert.Equal(600_000, meses[1].BaseCentavos);
        Assert.False(meses[1].Simplificado);
        Assert.Equal(0, meses[1].LivroCaixaASomarCentavos);
    }

    [Fact]
    public void DescontoSimplificadoSubstituiDeducoesMenores()
    {
        var mes = CarneLeao.Apurar(2026, 2, [new(Janeiro, 600_000, 0, 0, 0)])[0];

        Assert.True(mes.Simplificado);
        Assert.Equal(37_918, mes.DependentesCentavos);
        Assert.Equal(60_720, mes.DeducoesCentavos);
        Assert.Equal(39_454, mes.ImpostoCentavos);
    }

    [Theory]
    [InlineData(1, "um centavo")]
    [InlineData(100, "um real")]
    [InlineData(10_001, "cem reais e um centavo")]
    [InlineData(123_456, "mil duzentos e trinta e quatro reais e cinquenta e seis centavos")]
    [InlineData(100_100, "mil e um reais")]
    [InlineData(120_000, "mil e duzentos reais")]
    [InlineData(100_000_000, "um milhão de reais")]
    [InlineData(250_050_000, "dois milhões, quinhentos mil e quinhentos reais")]
    [InlineData(200_000_000_000, "dois bilhões de reais")]
    public void ValorPorExtenso(long centavos, string esperado) => Assert.Equal(esperado, Extenso.EmReais(centavos));
}
