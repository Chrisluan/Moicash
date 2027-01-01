using System.Net;
using System.Text.Json;
using Dominio.Lancamentos;

namespace Api.Tests;

public sealed class SimulacaoDominioTestes
{
    private static readonly DateOnly Hoje = new(2026, 1, 10);

    [Fact]
    public void ParcelasSomamOTotal()
    {
        var parcelas = SimulacaoCompra.Parcelar(1_000, 3, Hoje.AddMonths);
        Assert.Equal([334, 333, 333], parcelas.Select(p => p.ValorCentavos));
        Assert.Equal(Hoje.AddMonths(2), parcelas[^1].Data);
    }

    [Theory]
    [InlineData(40_000, Veredito.Pode)]
    [InlineData(95_000, Veredito.Atencao)]
    [InlineData(100_001, Veredito.NaoPode)]
    public void VereditoConsideraSaldoEReserva(long valor, Veredito esperado)
    {
        var saldos = Enumerable.Repeat(100_000L, 800).ToList();
        var avaliacao = SimulacaoCompra.Avaliar(saldos, Hoje, SimulacaoCompra.Parcelar(valor, 1, _ => Hoje), 10_000);
        Assert.Equal(esperado, avaliacao.Veredito);
        Assert.Equal(90_000, avaliacao.MaximoCentavos);
    }

    [Fact]
    public void SaldoAnteriorAPrimeiraParcelaNaoConta()
    {
        var saldos = Enumerable.Range(0, 800).Select(i => i < 5 ? -1L : 1_000L).ToList();
        var avaliacao = SimulacaoCompra.Avaliar(saldos, Hoje, SimulacaoCompra.Parcelar(500, 1, _ => Hoje.AddDays(5)), 0);
        Assert.Equal(Veredito.Pode, avaliacao.Veredito);
        Assert.Equal(500, avaliacao.MenorSaldoComCentavos);
    }
}

public sealed class SimulacaoTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private static readonly DateOnly Hoje = Lancar.Hoje;

    [Fact]
    public async Task DizSePodeConsiderandoOQueEstaAgendadoSemGravarNada()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var banco = await cliente.CriarContaAsync("Banco", 100_000);
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-70_000), Hoje.AddDays(10)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(200_000), Hoje.AddMonths(2)));

        var pode = await SimularAsync(cliente, banco, 20_000);
        Assert.Equal("pode", pode.Texto("veredito"));
        Assert.Equal(30_000, pode.GetProperty("maximoCentavos").GetInt64());

        var naoPode = await SimularAsync(cliente, banco, 50_000);
        Assert.Equal("naoPode", naoPode.Texto("veredito"));
        Assert.Contains("ficaNegativo", Motivos(naoPode));
        Assert.Equal(-20_000, naoPode.GetProperty("menorSaldoComCentavos").GetInt64());
        Assert.Equal(Hoje.AddMonths(2), naoPode.Data("aPartirDe"));

        Assert.Equal(2, (await cliente.TodosAsync()).Count);
    }

    [Fact]
    public async Task DisponivelEOMenorSaldoPrevistoMenosAReserva()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var banco = await cliente.CriarContaAsync("Banco", 100_000);
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-70_000), Hoje.AddDays(10)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(200_000), Hoje.AddMonths(2)));

        var disponivel = await cliente.LerAsync("/api/relatorios/disponivel");

        Assert.Equal(30_000, disponivel.GetProperty("disponivelCentavos").GetInt64());
        Assert.Equal(30_000, disponivel.GetProperty("menorSaldoCentavos").GetInt64());
        Assert.Equal(Hoje.AddDays(10), disponivel.Data("dataMenorSaldo"));

        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-50_000), Hoje.AddDays(20)));
        var negativo = await cliente.LerAsync("/api/relatorios/disponivel");

        Assert.Equal(0, negativo.GetProperty("disponivelCentavos").GetInt64());
        Assert.Equal(-20_000, negativo.GetProperty("menorSaldoCentavos").GetInt64());
    }

    [Fact]
    public async Task CartaoUsaVencimentoDaFaturaELimite()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var banco = await cliente.CriarContaAsync("Banco", 500_000);
        var cartao = Cliente.Id(await cliente.CriarAsync("cartoes", new
        {
            nome = "Cartão", diaVencimento = 10, diasFechamento = 7, limiteCentavos = 60_000, contaPagamentoId = banco,
        }));

        var cabe = await SimularAsync(cliente, cartao, 60_000, 3);
        Assert.Equal("pode", cabe.Texto("veredito"));
        Assert.Equal(60_000, cabe.GetProperty("meses").EnumerateArray().Sum(m => m.GetProperty("parcelasCentavos").GetInt64()));
        Assert.Equal(60_000, cabe.GetProperty("maximoCentavos").GetInt64());

        var estoura = await SimularAsync(cliente, cartao, 60_001, 3);
        Assert.Equal("naoPode", estoura.Texto("veredito"));
        Assert.Contains("limiteInsuficiente", Motivos(estoura));
    }

    [Fact]
    public async Task RecusaValorDataEContaInvalidos()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var banco = await cliente.CriarContaAsync("Banco", 100);

        foreach (var (consulta, status, codigo) in new[]
        {
            ($"contaId={banco}&valorCentavos=0", HttpStatusCode.BadRequest, "valor_invalido"),
            ($"contaId={banco}&valorCentavos=1&data={Hoje.AddDays(-1):yyyy-MM-dd}", HttpStatusCode.BadRequest, "data_invalida"),
            ($"contaId={Guid.NewGuid()}&valorCentavos=1", HttpStatusCode.NotFound, "nao_encontrado"),
        })
        {
            await Cliente.ExigirAsync(await cliente.Http.GetAsync($"/api/relatorios/posso-comprar?{consulta}"), status, codigo);
        }
    }

    private static Task<JsonElement> SimularAsync(Cliente cliente, Guid conta, long valor, int parcelas = 1) =>
        cliente.LerAsync($"/api/relatorios/posso-comprar?contaId={conta}&valorCentavos={valor}&parcelas={parcelas}");

    private static List<string?> Motivos(JsonElement resultado) =>
        resultado.GetProperty("motivos").EnumerateArray().Select(m => m.GetString()).ToList();
}
