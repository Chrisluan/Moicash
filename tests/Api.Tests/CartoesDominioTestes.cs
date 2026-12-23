using Dominio.Cadastros;
using Dominio.Cartoes;
using Dominio.Lancamentos;

namespace Api.Tests;

public sealed class CartoesDominioTestes
{
    private static readonly DateOnly Janeiro = new(2027, 1, 1);

    [Theory]
    [InlineData(10, 7, "2027-01-02", "2027-01-01")]
    [InlineData(10, 7, "2027-01-03", "2027-02-01")]
    [InlineData(10, 7, "2027-01-04", "2027-02-01")]
    [InlineData(5, 10, "2027-01-25", "2027-02-01")]
    [InlineData(5, 10, "2027-01-26", "2027-03-01")]
    [InlineData(31, 5, "2027-02-22", "2027-02-01")]
    [InlineData(31, 5, "2027-02-23", "2027-03-01")]
    [InlineData(31, 5, "2027-03-25", "2027-03-01")]
    public void CompraNoDiaDoFechamentoVaiParaASeguinte(int vencimento, int dias, string compra, string esperada)
    {
        var cartao = Novo(vencimento, dias);
        Assert.Equal(Data(esperada), cartao.Ciclo(Data(compra)));
    }

    [Fact]
    public void Dia31VenceNoUltimoDiaEVoltaDepois()
    {
        var cartao = Novo(31, 5);
        Assert.Equal(new DateOnly(2027, 2, 28), cartao.Vencimento(new(2027, 2, 1)));
        Assert.Equal(new DateOnly(2027, 3, 31), cartao.Vencimento(new(2027, 3, 1)));
    }

    [Fact]
    public void ParcelasMensaisCaemEmFaturasSeguidas()
    {
        var cartao = Novo(5, 10);
        var serie = new Recorrencia
        {
            Tipo = TipoRecorrencia.Parcelada,
            Frequencia = Frequencia.Mensal,
            Parcelas = 4,
            Ancora = new(2027, 1, 25),
            AncoraCompetencia = new(2027, 1, 25),
        };
        var alocacao = new AlocacaoFatura(cartao, null);
        var faturas = Enumerable.Range(1, 4).Select(seq =>
        {
            var parcela = new Lancamento { ContaId = cartao.Id, Recorrencia = serie, Seq = seq };
            parcela.Datar(serie.DataDe(seq), serie.CompetenciaDe(seq));
            return alocacao.Automatica(parcela).Month;
        });
        Assert.Equal([2, 3, 4, 5], faturas);
    }

    [Fact]
    public void PagamentoParcialPassaORestoEAdiantamentoViraCredito()
    {
        var cartao = Novo(10, 7);
        var faturas = Enumerable.Range(0, 3).Select(i => Fatura(cartao, Janeiro.AddMonths(i))).ToList();
        var somas = new Dictionary<Guid, SomaFatura>
        {
            [faturas[0].Id] = new(1_000, 400, 0),
            [faturas[1].Id] = new(500, 0, 1_300),
            [faturas[2].Id] = new(300, 0, 0),
        };

        var quadro = QuadroFaturas.Montar(cartao, faturas, somas, Janeiro.AddMonths(3));

        Assert.Equal([1_000, 1_100, 100, 100], quadro.Select(f => f.TotalCentavos));
        Assert.Equal([600, -200, 100, 100], quadro.Select(f => f.RestanteCentavos));
    }

    [Fact]
    public void PrevisaoAcumulaVencidasNaProximaSemContarDuasVezes()
    {
        var cartao = Novo(10, 7);
        var faturas = Enumerable.Range(0, 3).Select(i => Fatura(cartao, Janeiro.AddMonths(i))).ToList();
        var somas = faturas.ToDictionary(f => f.Id, _ => new SomaFatura(100, 0, 0));
        var quadro = QuadroFaturas.Montar(cartao, faturas, somas, Janeiro.AddMonths(3));

        var previstos = QuadroFaturas.Prever(quadro, new(2027, 1, 20)).ToList();

        Assert.Equal([200, 100], previstos.Select(p => p.ValorCentavos));
        Assert.Equal([2, 3], previstos.Select(p => p.Fatura.Competencia.Month));
    }

    private static Cartao Novo(int vencimento, int dias)
    {
        var cartao = new Cartao { Id = Guid.CreateVersion7(), Conta = new Conta(), PrimeiraFatura = Janeiro };
        cartao.DefinirCiclo(vencimento, dias);
        return cartao;
    }

    private static Fatura Fatura(Cartao cartao, DateOnly competencia)
    {
        var fatura = new Fatura { Id = Guid.CreateVersion7(), ContaId = cartao.Id, Competencia = competencia };
        fatura.Datar(cartao);
        return fatura;
    }

    private static DateOnly Data(string texto) => DateOnly.Parse(texto, System.Globalization.CultureInfo.InvariantCulture);
}
