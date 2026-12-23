using System.Net;
using System.Text.Json;

namespace Api.Tests;

public sealed class MetasTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private static readonly DateOnly Mes = new(Lancar.Hoje.Year, Lancar.Hoje.Month, 1);

    [Fact]
    public async Task AcompanhaCadaTipoSeparandoConfirmadoDeProjetado()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("Banco");
        var investimento = Cliente.Id(await cliente.CriarAsync("contas", new { nome = "Renda fixa", tipo = "investimento" }));
        var casa = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "Casa", tipo = "despesa" }));
        var luz = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "Luz", tipo = "despesa", paiId = casa }));
        var centro = Cliente.Id(await cliente.CriarAsync("centros", new { nome = "Obra", tipo = "custo" }));
        var projeto = Cliente.Id(await cliente.CriarAsync("projetos", new { nome = "Viagem" }));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, new { tipo = "despesa", valorCentavos = -3_000, categoriaId = luz, centroId = centro }, Mes, Mes));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, new { tipo = "despesa", valorCentavos = -2_000, categoriaId = casa, projetoId = projeto }, Mes));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, new { tipo = "despesa", valorCentavos = -500, projetoId = projeto }, Mes.AddYears(-3), Mes.AddYears(-3)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(10_000), Mes, Mes));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Para(investimento, -4_000), Mes, Mes));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(investimento, Lancar.Para(conta, -1_000), Mes));
        await CriarAsync(cliente, "categoria", 6_000, new { categoriaId = casa });
        await CriarAsync(cliente, "centro", 1_000, new { centroId = centro });
        await CriarAsync(cliente, "projeto", 9_000, new { projetoId = projeto });
        await CriarAsync(cliente, "economia", 2_000);
        await CriarAsync(cliente, "investimento", 5_000);

        var metas = await AcompanharAsync(cliente, Mes, Mes);
        Assert.Equal((6_000, 3_000, 5_000, true), metas["categoria"]);
        Assert.Equal((1_000, 3_000, 3_000, true), metas["centro"]);
        Assert.Equal((9_000, 500, 2_500, true), metas["projeto"]);
        Assert.Equal((2_000, 7_000, 5_000, false), metas["economia"]);
        Assert.Equal((5_000, 4_000, 3_000, false), metas["investimento"]);
        var doisMeses = await AcompanharAsync(cliente, Mes, Mes.AddMonths(1));
        Assert.Equal((12_000, 3_000, 5_000, true), doisMeses["categoria"]);
        Assert.Equal((9_000, 500, 2_500, true), doisMeses["projeto"]);
        Assert.Empty(await AcompanharAsync(cliente, Mes.AddMonths(-2), Mes.AddMonths(-1)));
    }

    [Fact]
    public async Task ValidaAlvoValorPeriodoESobreposicao()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var alheio = await servidor.NovoCliente().CadastrarAsync();
        var categoria = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "A", tipo = "despesa" }));
        var outra = await cliente.CriarAsync("categorias", new { nome = "B", tipo = "despesa" });
        var fora = Cliente.Id(await alheio.CriarAsync("categorias", new { nome = "C", tipo = "despesa" }));
        foreach (var (dados, codigo) in new (object, string)[]
        {
            (Dados("categoria", 1), "alvo_invalido"),
            (Dados("economia", 1, new { categoriaId = categoria }), "alvo_invalido"),
            (Dados("economia", 0), "valor_invalido"),
            (Dados("economia", 1, new { fim = Mes.AddMonths(-1) }), "periodo_invalido"),
            (Dados("categoria", 1, new { categoriaId = fora }), "referencia_invalida"),
        })
        {
            await Cliente.ExigirAsync(await cliente.PostAsync("/api/metas", dados), HttpStatusCode.BadRequest, codigo);
        }

        await CriarAsync(cliente, "categoria", 100, new { categoriaId = categoria, fim = Mes });
        await Cliente.ExigirAsync(
            await cliente.PostAsync("/api/metas", Dados("categoria", 1, new { categoriaId = categoria })), HttpStatusCode.Conflict, "meta_sobreposta");
        await CriarAsync(cliente, "categoria", 200, new { categoriaId = categoria, inicio = Mes.AddMonths(1) });
        await CriarAsync(cliente, "categoria", 300, new { categoriaId = Cliente.Id(outra) });
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/categorias/{Cliente.Id(outra)}", Cliente.Rev(outra)), HttpStatusCode.Conflict, "em_uso");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Post, $"/api/categorias/{Cliente.Id(outra)}/mesclar", Cliente.Rev(outra), new { destinoId = categoria }),
            HttpStatusCode.Conflict,
            "meta_sobreposta");
        var nova = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "D", tipo = "despesa" }));
        await cliente.AgirAsync(outra, "categorias", "mesclar", new { destinoId = nova });
        var metas = (await cliente.LerAsync("/api/metas")).GetProperty("itens").EnumerateArray().ToList();
        Assert.Equal(nova, metas.Single(m => m.Valor() == 300).GetProperty("categoriaId").GetGuid());
    }

    [Fact]
    public async Task OutroTenantESemModuloNaoAlcancamMetas()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var intruso = await servidor.NovoCliente().CadastrarAsync();
        var conta = await dono.CriarContaAsync("Banco");
        var meta = await CriarAsync(dono, "economia", 100);
        var rota = $"/api/metas/{Cliente.Id(meta)}";
        await Cliente.ExigirAsync(await intruso.Http.GetAsync(rota), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await intruso.EnviarAsync(HttpMethod.Put, rota, Cliente.Rev(meta), Dados("economia", 1)), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await intruso.EnviarAsync(HttpMethod.Delete, rota, Cliente.Rev(meta)), HttpStatusCode.NotFound);
        Assert.Empty((await intruso.LerAsync("/api/metas")).GetProperty("itens").EnumerateArray());
        Assert.Empty(await AcompanharAsync(intruso, Mes, Mes));
        Assert.DoesNotContain(Cliente.Id(meta).ToString(), (await intruso.LerAsync("/api/sync")).GetRawText(), StringComparison.Ordinal);
        Assert.Contains(Cliente.Id(meta).ToString(), (await dono.LerAsync("/api/sync")).GetRawText(), StringComparison.Ordinal);

        var semModulo = await dono.RestringirAsync(
            servidor, new { lancamentos = "escrita", cadastros = "escrita" }, new() { [conta] = "escrita" });
        await Cliente.ExigirAsync(await semModulo.Http.GetAsync(rota), HttpStatusCode.Forbidden);
        await Cliente.ExigirAsync(await semModulo.PostAsync("/api/metas", Dados("investimento", 1)), HttpStatusCode.Forbidden);
        await Cliente.ExigirAsync(
            await semModulo.Http.GetAsync($"/api/metas/acompanhamento?de={Mes:yyyy-MM-dd}&ate={Mes:yyyy-MM-dd}"), HttpStatusCode.Forbidden);
        Assert.DoesNotContain(Cliente.Id(meta).ToString(), (await semModulo.LerAsync("/api/sync")).GetRawText(), StringComparison.Ordinal);
        await Cliente.ExigirAsync(await dono.EnviarAsync(HttpMethod.Put, rota, 1, Dados("economia", 1)), HttpStatusCode.PreconditionFailed);
        await Cliente.ExigirAsync(await dono.EnviarAsync(HttpMethod.Put, rota, Cliente.Rev(meta), Dados("economia", 1)), HttpStatusCode.OK);
    }

    private static Task<JsonElement> CriarAsync(Cliente cliente, string tipo, long valorCentavos, object? extras = null) =>
        cliente.CriarAsync("metas", Dados(tipo, valorCentavos, extras));

    private static Dictionary<string, JsonElement> Dados(string tipo, long valorCentavos, object? extras = null)
    {
        var campos = Campos(new { nome = tipo, tipo, valorCentavos, inicio = Mes });
        foreach (var (nome, valor) in Campos(extras ?? new { }))
        {
            campos[nome] = valor;
        }

        return campos;
    }

    private static Dictionary<string, JsonElement> Campos(object dados) =>
        JsonSerializer.SerializeToElement(dados).EnumerateObject().ToDictionary(p => p.Name, p => p.Value);

    private static async Task<Dictionary<string, (long Planejado, long Confirmado, long Projetado, bool Teto)>> AcompanharAsync(
        Cliente cliente,
        DateOnly de,
        DateOnly ate) =>
        (await cliente.LerAsync($"/api/metas/acompanhamento?de={de:yyyy-MM-dd}&ate={ate:yyyy-MM-dd}")).EnumerateArray().ToDictionary(
            m => m.Texto("tipo"),
            m => (
                m.GetProperty("planejadoCentavos").GetInt64(),
                m.GetProperty("confirmadoCentavos").GetInt64(),
                m.GetProperty("projetadoCentavos").GetInt64(),
                m.GetProperty("teto").GetBoolean()));
}
