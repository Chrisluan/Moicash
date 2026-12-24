using Api.Features.Investimentos;
using Dominio.Comum;
using Dominio.Investimentos;

namespace Api.Tests;

public sealed class InvestimentosCalculoTestes
{
    private static readonly DateOnly Dia = new(2025, 3, 10);

    [Fact]
    public void CustoMedioIncluiCustosEDesdobramentoNaoMudaOValor()
    {
        var ativo = Novo(ClasseAtivo.Acao);

        var posicao = Posicao.Calcular(ativo,
        [
            Op(ativo, TipoOperacao.Compra, 0, 100, 100_000, 1_000),
            Op(ativo, TipoOperacao.Compra, 1, 100, 200_000, 1_000),
            Op(ativo, TipoOperacao.Desdobramento, 2, 2, 0),
            Op(ativo, TipoOperacao.Bonificacao, 3, 40, 8_000),
            Op(ativo, TipoOperacao.Venda, 4, 110, 100_000, 500),
        ]);

        Assert.Equal(330, posicao.Quantidade);
        Assert.Equal(232_500, posicao.Custo.Reais);
        var venda = Assert.Single(posicao.Resultados);
        Assert.Equal((100_000, 22_000, false), (venda.AlienadoCentavos, venda.ResultadoCentavos, venda.DayTrade));
    }

    [Fact]
    public void DayTradeCasaNaMesmaCorretoraEORestoVaiParaOCustoMedio()
    {
        var ativo = Novo(ClasseAtivo.Acao);

        var posicao = Posicao.Calcular(ativo,
        [
            Op(ativo, TipoOperacao.Compra, 0, 100, 100_000),
            Op(ativo, TipoOperacao.Venda, 1, 150, 180_000, 0, "Alfa"),
            Op(ativo, TipoOperacao.Compra, 1, 100, 110_000, 0, "alfa"),
            Op(ativo, TipoOperacao.Compra, 1, 10, 13_000, 0, "Beta"),
        ]);

        Assert.Equal([(true, 10_000L), (false, 8_636L)], posicao.Resultados.Select(r => (r.DayTrade, r.ResultadoCentavos)));
        Assert.Equal(60, posicao.Quantidade);
    }

    [Fact]
    public void OpcaoLancadaViraGanhoNoVencimentoEAcaoNaoFicaNegativa()
    {
        var opcao = Novo(ClasseAtivo.Opcao);
        var lancada = Posicao.Calcular(opcao, [Op(opcao, TipoOperacao.Venda, 0, 100, 5_000, 100), Op(opcao, TipoOperacao.Vencimento, 9, 100, 0)]);
        var titular = Posicao.Calcular(opcao, [Op(opcao, TipoOperacao.Compra, 0, 100, 5_000, 100), Op(opcao, TipoOperacao.Vencimento, 9, 100, 0)]);
        var recomprada = Posicao.Calcular(opcao, [Op(opcao, TipoOperacao.Venda, 0, 100, 5_000), Op(opcao, TipoOperacao.Compra, 1, 100, 2_000)]);

        Assert.Equal(4_900, Assert.Single(lancada.Resultados).ResultadoCentavos);
        Assert.Equal(-5_100, Assert.Single(titular.Resultados).ResultadoCentavos);
        Assert.Equal(3_000, Assert.Single(recomprada.Resultados).ResultadoCentavos);
        Assert.Equal((0m, 0m), (recomprada.Quantidade, recomprada.Custo.Reais));
        var acao = Novo(ClasseAtivo.Acao);
        var erro = Assert.Throws<ErroAplicacao>(() => Posicao.Calcular(acao, [Op(acao, TipoOperacao.Venda, 0, 1, 100)]));
        Assert.Equal("quantidade_insuficiente", erro.Codigo);
    }

    [Theory]
    [InlineData(2_000_000, 100_000, 100_000, 0)]
    [InlineData(2_000_001, 100_000, 0, 15_000)]
    public void AcoesSaoIsentasAteOLimiteDoMes(long vendas, long ganho, long isento, long darf)
    {
        var mes = Mes(ImpostoInvestimentos.ApurarMeses(2025, [Resultado(ClasseAtivo.Acao, Dia, vendas, ganho)], []), 3);

        Assert.Equal((isento, darf), (mes.IsentoAcoesCentavos, mes.DarfBolsaCentavos));
    }

    [Fact]
    public void PrejuizoCompensaSoNoMesmoGrupoEAtravessaOAno()
    {
        var meses = ImpostoInvestimentos.ApurarMeses(
            2025,
            [
                Resultado(ClasseAtivo.Acao, new DateOnly(2023, 5, 2), 100_000, -50_000),
                Resultado(ClasseAtivo.Acao, new DateOnly(2024, 5, 2), 100_000, -30_000, true),
                Resultado(ClasseAtivo.Etf, Dia, 500_000, 200_000),
                Resultado(ClasseAtivo.Fii, Dia, 500_000, 100_000),
                Resultado(ClasseAtivo.Acao, Dia, 500_000, 40_000, true),
            ],
            []);

        var mes = Mes(meses, 3);
        Assert.Equal((50_000, 22_500), (mes.Comum.CompensadoCentavos, mes.Comum.ImpostoCentavos));
        Assert.Equal((0, 20_000), (mes.Imobiliario.CompensadoCentavos, mes.Imobiliario.ImpostoCentavos));
        Assert.Equal((30_000, 2_000), (mes.DayTrade.CompensadoCentavos, mes.DayTrade.ImpostoCentavos));
        Assert.Equal(44_500, mes.DarfBolsaCentavos);
    }

    [Fact]
    public void ImpostoRetidoAbateNoAnoEDarfPequenoAcumula()
    {
        var meses = ImpostoInvestimentos.ApurarMeses(
            2025,
            [
                Resultado(ClasseAtivo.Etf, new DateOnly(2025, 1, 10), 100_000, 6_000),
                Resultado(ClasseAtivo.Etf, new DateOnly(2025, 2, 10), 100_000, 6_000),
            ],
            [new ValorNoMes(new DateOnly(2024, 12, 5), 5_000), new ValorNoMes(new DateOnly(2025, 1, 10), 100)]);

        Assert.Equal((100, 0, 800), (meses[0].RetidoUsadoCentavos, meses[0].DarfBolsaCentavos, meses[0].DarfBolsaAcumuladoCentavos));
        Assert.Equal((1_700, 0), (meses[1].DarfBolsaCentavos, meses[1].DarfBolsaAcumuladoCentavos));
    }

    [Theory]
    [InlineData(3_500_000, 1_000_000, 0)]
    [InlineData(3_500_001, 1_000_000, 150_000)]
    [InlineData(900_000_000, 600_000_000, 92_500_000)]
    public void CriptoSegueOGanhoDeCapitalSemCompensarPerda(long vendas, long ganho, long imposto)
    {
        var meses = ImpostoInvestimentos.ApurarMeses(
            2025, [Resultado(ClasseAtivo.Cripto, Dia, vendas, ganho), Resultado(ClasseAtivo.Cripto, Dia, 0, -500_000)], []);

        Assert.Equal(imposto, Mes(meses, 3).DarfCriptoCentavos);
    }

    [Fact]
    public void ExteriorSomaNoAnoECompensaPerdaAnterior()
    {
        var exterior = ImpostoInvestimentos.ApurarExterior(
            2025,
            [Resultado(ClasseAtivo.Exterior, new DateOnly(2024, 6, 1), 0, -20_000), Resultado(ClasseAtivo.Exterior, Dia, 0, 100_000)],
            [new ValorNoMes(Dia, 20_000)]);

        Assert.Equal(new ApuracaoExterior(20_000, 100_000, 20_000, 100_000, 15_000, 0), exterior);
        Assert.True(Mes(ImpostoInvestimentos.ApurarMeses(2023, [Resultado(ClasseAtivo.Etf, new DateOnly(2023, 3, 1), 100, 100)], []), 3).SemRegra);
    }

    [Fact]
    public void DesempenhoDescontaOsAportes()
    {
        var janeiro = new DateOnly(2025, 1, 1);
        var meses = Desempenho.PorMes(
            0,
            [(janeiro, 110_000), (janeiro.AddMonths(1), 231_000)],
            [new FluxoInvestimento(janeiro, 100_000), new FluxoInvestimento(janeiro.AddMonths(1), 100_000)]);

        Assert.Equal(0.10, meses[0].Retorno, 6);
        Assert.Equal(0.10, meses[1].Retorno, 6);
        Assert.Equal(0.21, meses[1].Acumulado, 6);
        Assert.Equal(0.10, Desempenho.TaxaInterna([new(janeiro, -100_000), new(janeiro.AddYears(1), 110_000)])!.Value, 6);
        Assert.Equal(0.034641, Desempenho.Volatilidade([0.01, 0.02, 0.03])!.Value, 6);
        Assert.Equal(3.464102, Desempenho.Sharpe([0.01, 0.02, 0.03], [0.01, 0.01, 0.01])!.Value, 5);
        Assert.Null(Desempenho.TaxaInterna([new(janeiro, -1)]));
    }

    [Fact]
    public void NotaDeCorretagemRateiaCustosEImposto()
    {
        var negocios = LeitorNota.LerNota(
        [
            "Nr. nota Folha Data pregão",
            "123.456 1 10/03/2025",
            "1-BOVESPA C VISTA PETROBRAS PN N2 100 30,00 3.000,00 D",
            "1-BOVESPA V FRACIONARIO VALE ON NM 10 100,00 1.000,00 C",
            "Taxa de liquidação 3,00 D",
            "Emolumentos 1,00 D",
            "I.R.R.F. s/ operações, base R$1.000,00 0,05",
        ]);

        Assert.Equal(
            [
                new NegocioLido(Dia, "PETROBRAS PN N2", TipoOperacao.Compra, 100, 300_000, 300, 0, null),
                new NegocioLido(Dia, "VALE ON NM", TipoOperacao.Venda, 10, 100_000, 100, 5, null),
            ],
            negocios);
    }

    private static Ativo Novo(ClasseAtivo classe) => new() { Id = Guid.CreateVersion7(), Nome = "Ativo", Classe = classe };

    private static Operacao Op(
        Ativo ativo, TipoOperacao tipo, int dia, decimal quantidade, long valor, long custos = 0, string? instituicao = null) => new()
        {
            Id = Guid.CreateVersion7(),
            AtivoId = ativo.Id,
            Tipo = tipo,
            Data = Dia.AddDays(dia),
            Quantidade = quantidade,
            ValorCentavos = valor,
            CustosCentavos = custos,
            Instituicao = instituicao,
        };

    private static ResultadoOperacao Resultado(ClasseAtivo classe, DateOnly data, long alienado, long resultado, bool dayTrade = false) =>
        new(Guid.Empty, classe, data, dayTrade, alienado, resultado);

    private static MesInvestimentos Mes(List<MesInvestimentos> meses, int mes) => meses.Single(m => m.Mes.Month == mes);
}
