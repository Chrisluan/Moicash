using System.Net;
using System.Text.Json;

namespace Api.Tests;

public sealed class FiscalTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private static readonly DateOnly Janeiro = new(2026, 1, 10);

    [Fact]
    public async Task CarneLeaoSomaOQueFoiRecebidoPorCategoria()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        Assert.True((await cliente.LerAsync("/api/carne-leao/2026")).GetProperty("semCategorias").GetBoolean());
        var conta = await cliente.CriarContaAsync("Banco");
        var consultas = await CategoriaAsync(cliente, "Consultas", "receita", "rendimento");
        var sala = await CategoriaAsync(cliente, "Sala", "despesa", "livroCaixa");
        var outra = await CategoriaAsync(cliente, "Presente", "receita", null);
        await LancarAsync(cliente, conta, 1_000_000, consultas, true);
        await LancarAsync(cliente, conta, -200_000, sala, true);
        await LancarAsync(cliente, conta, 300_000, outra, true);
        await LancarAsync(cliente, conta, 900_000, consultas, false);

        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, "/api/carne-leao/2026", null, new { dependentes = 1 }), HttpStatusCode.OK);
        var apuracao = await cliente.LerAsync("/api/carne-leao/2026");
        var janeiro = apuracao.GetProperty("meses")[0];

        Assert.Equal("0190", apuracao.Texto("codigoReceita"));
        Assert.Equal(1_000_000, janeiro.GetProperty("rendimentosCentavos").GetInt64());
        Assert.Equal(200_000, janeiro.GetProperty("livroCaixaUsadoCentavos").GetInt64());
        Assert.Equal(218_959, janeiro.GetProperty("deducoesCentavos").GetInt64());
        Assert.Equal(123_913, janeiro.GetProperty("impostoCentavos").GetInt64());
        Assert.Equal(12, apuracao.GetProperty("meses").GetArrayLength());

        var alheio = await servidor.NovoCliente().CadastrarAsync();
        var vazio = await alheio.LerAsync("/api/carne-leao/2026");
        Assert.Equal(0, vazio.GetProperty("dependentes").GetInt32());
        Assert.Equal(0, vazio.GetProperty("meses")[0].GetProperty("rendimentosCentavos").GetInt64());
    }

    [Fact]
    public async Task ClassificacaoPrecisaCombinarComOTipo()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        await Cliente.ExigirAsync(
            await cliente.PostAsync("/api/categorias", new { nome = "Casa", tipo = "despesa", carneLeao = "rendimento" }),
            HttpStatusCode.BadRequest,
            "carne_leao_invalido");
    }

    [Fact]
    public async Task ReciboNumeraPorEspacoEIsolaOsDados()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("Banco");
        var pago = await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(123_456), Janeiro, Janeiro));
        var pendente = await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(500), Janeiro));
        var dados = new { pagador = "Maria", pagadorDocumento = "529.982.247-25", recebedor = "João", referente = "Consulta" };

        var primeiro = await cliente.CriarAsync($"lancamentos/{Cliente.Id(pago)}/recibos", dados);
        var segundo = await cliente.CriarAsync($"lancamentos/{Cliente.Id(pago)}/recibos", dados);

        Assert.Equal(1, primeiro.GetProperty("numero").GetInt32());
        Assert.Equal(2, segundo.GetProperty("numero").GetInt32());
        Assert.Equal("mil duzentos e trinta e quatro reais e cinquenta e seis centavos", primeiro.Texto("valorPorExtenso"));
        Assert.Equal("52998224725", primeiro.Texto("pagadorDocumento"));
        await Cliente.ExigirAsync(
            await cliente.PostAsync($"/api/lancamentos/{Cliente.Id(pendente)}/recibos", dados), HttpStatusCode.Conflict, "recibo_indisponivel");

        var alheio = await servidor.NovoCliente().CadastrarAsync();
        await Cliente.ExigirAsync(await alheio.PostAsync($"/api/lancamentos/{Cliente.Id(pago)}/recibos", dados), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await alheio.Http.GetAsync($"/api/recibos/{Cliente.Id(primeiro)}"), HttpStatusCode.NotFound);
        Assert.Equal(0, (await alheio.LerAsync("/api/recibos")).GetProperty("itens").GetArrayLength());
        var pagina = await cliente.LerAsync("/api/recibos?limite=1");
        Assert.Equal(2, pagina.GetProperty("itens")[0].GetProperty("numero").GetInt32());
        Assert.Equal(1, (await cliente.LerAsync($"/api/recibos?limite=1&cursor={pagina.Texto("proximo")}")).GetProperty("itens")[0].GetProperty("numero").GetInt32());
        var leitor = await cliente.RestringirAsync(servidor, new { lancamentos = "leitura" }, []);
        await Cliente.ExigirAsync(await leitor.Http.GetAsync($"/api/recibos/{Cliente.Id(primeiro)}"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CotacaoConsolidaOsSaldos()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        await cliente.CriarContaAsync("Banco", 10_000);
        await cliente.CriarContaAsync("Dólar", 1_000, "USD");
        await cliente.CriarContaAsync("Euro", 1_000, "EUR");
        var hoje = Lancar.Hoje;
        await CotarAsync(cliente, "USD", hoje.AddDays(-30), "4");
        await CotarAsync(cliente, "USD", hoje.AddDays(-1), "5");
        var atual = await CotarAsync(cliente, "USD", hoje.AddDays(-1), "5.4321");

        var consolidado = (await cliente.LerAsync("/api/contas/saldos")).GetProperty("consolidado");

        Assert.Equal(15_432, consolidado.GetProperty("confirmadoCentavos").GetInt64());
        Assert.Equal("EUR", Assert.Single(consolidado.GetProperty("semCotacao").EnumerateArray()).GetString());
        Assert.Equal("5.4321", atual.Texto("valor"));
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, "/api/cambios", null, new { moeda = "USD", data = hoje, valor = "0" }),
            HttpStatusCode.BadRequest,
            "cotacao_invalida");

        var alheio = await servidor.NovoCliente().CadastrarAsync();
        Assert.Equal(0, (await alheio.LerAsync("/api/cambios")).GetArrayLength());
        await Cliente.ExigirAsync(
            await alheio.EnviarAsync(HttpMethod.Delete, $"/api/cambios/{Cliente.Id(atual)}"), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/cambios/{Cliente.Id(atual)}"), HttpStatusCode.NoContent);
        Assert.Equal(1, (await cliente.LerAsync("/api/cambios")).GetArrayLength());
    }

    private static async Task<Guid> CategoriaAsync(Cliente cliente, string nome, string tipo, string? carneLeao) =>
        Cliente.Id(await cliente.CriarAsync("categorias", new { nome, tipo, carneLeao }));

    private static Task<JsonElement> LancarAsync(Cliente cliente, Guid conta, long valor, Guid categoria, bool confirmado) =>
        cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(valor, categoria), Janeiro, confirmado ? Janeiro : null));

    private static async Task<JsonElement> CotarAsync(Cliente cliente, string moeda, DateOnly data, string valor)
    {
        var resposta = await cliente.EnviarAsync(HttpMethod.Put, "/api/cambios", null, new { moeda, data, valor });
        await Cliente.ExigirAsync(resposta, HttpStatusCode.OK);
        return await Cliente.CorpoAsync(resposta);
    }
}
