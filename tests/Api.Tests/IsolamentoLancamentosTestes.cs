using System.Net;
using System.Text.Json;

namespace Api.Tests;

public sealed class IsolamentoLancamentosTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    [Theory]
    [InlineData("contas", """{"nome":"Segredo","tipo":"corrente"}""")]
    [InlineData("categorias", """{"nome":"Segredo","tipo":"despesa"}""")]
    [InlineData("centros", """{"nome":"Segredo","tipo":"custo"}""")]
    [InlineData("projetos", """{"nome":"Segredo"}""")]
    [InlineData("contatos", """{"nome":"Segredo","tipo":"cliente"}""")]
    [InlineData("tags", """{"nome":"Segredo"}""")]
    public async Task CadastroDeOutroTenantResponde404(string recurso, string dados)
    {
        var a = await servidor.NovoCliente().CadastrarAsync();
        var b = await servidor.NovoCliente().CadastrarAsync();
        var corpo = JsonSerializer.Deserialize<JsonElement>(dados);
        var alheio = await a.CriarAsync(recurso, corpo);
        var proprio = await b.CriarAsync(recurso, corpo);
        var rota = $"/api/{recurso}/{Cliente.Id(alheio)}";

        await Cliente.ExigirAsync(await b.Http.GetAsync(rota), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await b.EnviarAsync(HttpMethod.Put, rota, Cliente.Rev(alheio), corpo), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await b.EnviarAsync(HttpMethod.Delete, rota, Cliente.Rev(alheio)), HttpStatusCode.NotFound);
        Assert.Equal(1, (await b.LerAsync($"/api/{recurso}")).GetProperty("itens").GetArrayLength());
        if (recurso != "contas")
        {
            await Cliente.ExigirAsync(
                await b.EnviarAsync(HttpMethod.Post, $"{rota}/mesclar", Cliente.Rev(alheio), new { destinoId = Cliente.Id(proprio) }), HttpStatusCode.NotFound);
            await Cliente.ExigirAsync(
                await b.EnviarAsync(HttpMethod.Post, $"/api/{recurso}/{Cliente.Id(proprio)}/mesclar", Cliente.Rev(proprio), new { destinoId = Cliente.Id(alheio) }),
                HttpStatusCode.BadRequest, "destino_invalido");
        }
    }

    [Fact]
    public async Task LancamentoDeOutroTenantResponde404EmTodaRota()
    {
        var a = await servidor.NovoCliente().CadastrarAsync();
        var b = await servidor.NovoCliente().CadastrarAsync();
        var contaA = await a.CriarContaAsync("A", 100);
        var contaB = await b.CriarContaAsync("B");
        var alheio = await a.CriarAsync("lancamentos", Lancar.Dados(contaA, Lancar.Item(-10), Lancar.Hoje, Lancar.Hoje, descricao: "Segredo"));
        var rota = $"/api/lancamentos/{Cliente.Id(alheio)}";
        var rev = Cliente.Rev(alheio);

        await Cliente.ExigirAsync(await b.Http.GetAsync(rota), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await b.EnviarAsync(HttpMethod.Put, rota, rev, Lancar.Dados(contaB, Lancar.Item(-1))), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await b.EnviarAsync(HttpMethod.Delete, $"{rota}?escopo=todos", rev), HttpStatusCode.NotFound);
        foreach (var (acao, corpo) in new (string, object)[]
        {
            ("confirmar", new { }), ("desconfirmar", new { }), ("conciliar", new { contaId = contaA }), ("estornar", new { }),
        })
        {
            await Cliente.ExigirAsync(await b.EnviarAsync(HttpMethod.Post, $"{rota}/{acao}", rev, corpo), HttpStatusCode.NotFound);
        }

        await Cliente.ExigirAsync(await b.PostAsync("/api/lancamentos/reordenar", new { ids = new[] { Cliente.Id(alheio) } }), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(
            await b.PostAsync("/api/lancamentos/lote", new { acao = "excluir", alvos = new[] { new { id = Cliente.Id(alheio), rev } } }), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await b.Http.GetAsync($"/api/contas/{contaA}/extrato?de=2026-01-01&ate=2027-12-31"), HttpStatusCode.NotFound);
        Assert.Empty(await b.TodosAsync());
        Assert.Single((await b.LerAsync("/api/contas/saldos")).GetProperty("contas").EnumerateArray());
        Assert.DoesNotContain("Segredo", (await b.LerAsync("/api/sync")).GetRawText(), StringComparison.Ordinal);
        Assert.Equal(rev, Cliente.Rev(await a.LerAsync(rota)));
    }

    [Fact]
    public async Task NaoReferenciaCadastroDeOutroTenant()
    {
        var a = await servidor.NovoCliente().CadastrarAsync();
        var b = await servidor.NovoCliente().CadastrarAsync();
        var contaA = await a.CriarContaAsync("A");
        var contaB = await b.CriarContaAsync("B");
        var categoria = Cliente.Id(await a.CriarAsync("categorias", new { nome = "X", tipo = "despesa" }));
        var centro = Cliente.Id(await a.CriarAsync("centros", new { nome = "X", tipo = "custo" }));
        var projeto = Cliente.Id(await a.CriarAsync("projetos", new { nome = "X" }));
        var contato = Cliente.Id(await a.CriarAsync("contatos", new { nome = "X", tipo = "cliente" }));
        var tag = Cliente.Id(await a.CriarTagAsync("X"));
        var item = new { tipo = "despesa", valorCentavos = -1 };

        foreach (var dados in new object[]
        {
            Lancar.Dados(contaA, item),
            Lancar.Dados(contaB, Lancar.Para(contaA, -1)),
            Lancar.Dados(contaB, Lancar.Item(-1, categoria)),
            Lancar.Dados(contaB, new { tipo = "despesa", valorCentavos = -1, centroId = centro }),
            Lancar.Dados(contaB, new { tipo = "despesa", valorCentavos = -1, projetoId = projeto }),
            new { contaId = contaB, descricao = "X", dataPrevista = Lancar.Hoje, itens = new[] { item }, contatoId = contato },
            new { contaId = contaB, descricao = "X", dataPrevista = Lancar.Hoje, itens = new[] { item }, tagIds = new[] { tag } },
        })
        {
            await Cliente.ExigirAsync(await b.PostAsync("/api/lancamentos", dados), HttpStatusCode.BadRequest, "referencia_invalida");
        }

        await Cliente.ExigirAsync(
            await b.PostAsync("/api/categorias", new { nome = "Y", tipo = "despesa", paiId = categoria }), HttpStatusCode.BadRequest, "referencia_invalida");
    }
}
