using System.Net;
using System.Text.Json;

namespace Api.Tests;

public sealed class FechamentoTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private static readonly DateOnly Hoje = Lancar.Hoje;
    private static readonly DateOnly Limite = Hoje.AddDays(-10);

    [Fact]
    public async Task PeriodoFechadoNaoAceitaCriarEditarExcluir()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("Banco", 100_000);
        var categoria = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "Casa", tipo = "despesa" }));
        var antigo = await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-1_000), Limite, Limite));
        var pendente = await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-2_000), Limite));
        var novo = await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-3_000), Hoje, Hoje));
        await FecharAsync(cliente, Limite);

        await RecusaAsync(cliente.PostAsync("/api/lancamentos", Lancar.Dados(conta, Lancar.Item(-1), Limite)));
        await RecusaAsync(cliente.EnviarAsync(HttpMethod.Put, Rota(antigo), Cliente.Rev(antigo), Lancar.Dados(conta, Lancar.Item(-1_000), Hoje, Hoje)));
        await RecusaAsync(cliente.EnviarAsync(HttpMethod.Put, Rota(antigo), Cliente.Rev(antigo), Lancar.Dados(conta, Lancar.Item(-1_000, categoria), Limite, Limite)));
        await RecusaAsync(cliente.EnviarAsync(HttpMethod.Put, Rota(novo), Cliente.Rev(novo), Lancar.Dados(conta, Lancar.Item(-3_000), Limite, Limite)));
        await RecusaAsync(cliente.EnviarAsync(HttpMethod.Delete, Rota(antigo), Cliente.Rev(antigo)));
        await RecusaAsync(cliente.EnviarAsync(HttpMethod.Post, $"{Rota(antigo)}/desconfirmar", Cliente.Rev(antigo)));
        await RecusaAsync(cliente.PostAsync(
            "/api/lancamentos/lote", new { acao = "excluir", alvos = new[] { new { id = Cliente.Id(antigo), rev = Cliente.Rev(antigo) } } }));
        var linha = new { numero = 1, chave = "f:1", contaId = conta, dataPrevista = Limite, dataEfetiva = Limite, descricao = "X", itens = new[] { Lancar.Item(-1) } };
        await RecusaAsync(cliente.PostAsync("/api/importacoes", new { linhas = new[] { linha } }));
        var sync = (await cliente.SincronizarAsync(new
        {
            opId = Guid.NewGuid(), entidade = "lancamento", id = Guid.CreateVersion7(), acao = "criar", revBase = 0L,
            dados = Lancar.Dados(conta, Lancar.Item(-1), Limite),
        }))[0];
        Assert.Equal("rejeitada", sync.GetProperty("estado").GetString());
        Assert.Contains("periodo_fechado", sync.GetRawText(), StringComparison.Ordinal);

        Assert.Equal((94_000 + 3_000 - 1_000, 94_000), await cliente.SaldoAsync(conta));
        await cliente.AgirAsync(antigo, "lancamentos", "estornar", new { data = Hoje });
        await cliente.AgirAsync(pendente, "lancamentos", "confirmar", new { dataEfetiva = Hoje });
        Assert.Equal((95_000, 95_000), await cliente.SaldoAsync(conta));

        await FecharAsync(cliente, null);
        await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-1), Limite));
    }

    [Fact]
    public async Task SoAdministradorFechaEUmEspacoNaoAfetaOutro()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var editor = await dono.ConvidarAsync(await servidor.NovoCliente().CadastrarAsync(), "editor");
        var outro = await servidor.NovoCliente().CadastrarAsync();
        await FecharAsync(dono, Limite);

        Assert.Equal(Limite, (await editor.LerAsync("/api/fechamento")).Data("ate"));
        await Cliente.ExigirAsync(await editor.EnviarAsync(HttpMethod.Put, "/api/fechamento", null, new { ate = Hoje }), HttpStatusCode.Forbidden);
        await Cliente.ExigirAsync(
            await dono.EnviarAsync(HttpMethod.Put, "/api/fechamento", null, new { ate = Hoje.AddDays(1) }), HttpStatusCode.BadRequest, "data_futura");
        Assert.Equal(JsonValueKind.Null, (await outro.LerAsync("/api/fechamento")).GetProperty("ate").ValueKind);
        await outro.CriarAsync("lancamentos", Lancar.Dados(await outro.CriarContaAsync("Banco"), Lancar.Item(-1), Limite));
        Assert.Contains("fechamento", (await dono.LerAsync("/api/auditoria")).GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ConciliaVariosEConfereSaldo()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var banco = await cliente.CriarContaAsync("Banco", 10_000);
        var carteira = await cliente.CriarContaAsync("Carteira");
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-1_000), Hoje, Hoje));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(carteira, Lancar.Para(banco, -500), Hoje, Hoje));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-700), Hoje));
        var rota = $"/api/contas/{banco}/conciliacao";

        var antes = await cliente.LerAsync($"{rota}?ate={Hoje:yyyy-MM-dd}");
        Assert.Equal(10_000, antes.GetProperty("saldoConciliadoCentavos").GetInt64());
        Assert.Equal([-1_000, 500], antes.GetProperty("itens").EnumerateArray().Select(i => i.Valor()));
        var alvos = antes.GetProperty("itens").EnumerateArray()
            .Select(i => new { id = i.GetProperty("lancamentoId").GetGuid(), rev = Cliente.Rev(i) }).ToList();

        var intruso = await servidor.NovoCliente().CadastrarAsync();
        var propria = await intruso.CriarContaAsync("Minha");
        await Cliente.ExigirAsync(await intruso.Http.GetAsync($"{rota}?ate={Hoje:yyyy-MM-dd}"), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await intruso.PostAsync(rota, new { alvos }), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await intruso.PostAsync($"/api/contas/{propria}/conciliacao", new { alvos }), HttpStatusCode.NotFound);

        await Cliente.ExigirAsync(await cliente.PostAsync(rota, new { alvos }), HttpStatusCode.NoContent);
        var depois = await cliente.LerAsync($"{rota}?ate={Hoje:yyyy-MM-dd}");
        Assert.Equal(9_500, depois.GetProperty("saldoConciliadoCentavos").GetInt64());
        Assert.Equal(0, depois.GetProperty("itens").GetArrayLength());
        Assert.Equal(2, (await cliente.LerAsync($"/api/contas/{carteira}/conciliacao?ate={Hoje:yyyy-MM-dd}")).GetProperty("itens").GetArrayLength() + 1);
    }

    [Fact]
    public async Task RegraIsolaTenantEAcompanhaMesclagem()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var intruso = await servidor.NovoCliente().CadastrarAsync();
        var casa = await cliente.CriarAsync("categorias", new { nome = "Casa", tipo = "despesa" });
        var lar = await cliente.CriarAsync("categorias", new { nome = "Lar", tipo = "despesa" });
        var regra = await cliente.CriarAsync("regras", new { nome = "Aluguel", categoriaId = Cliente.Id(casa) });
        var rota = $"/api/regras/{Cliente.Id(regra)}";

        await Cliente.ExigirAsync(await intruso.Http.GetAsync(rota), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await intruso.EnviarAsync(HttpMethod.Put, rota, Cliente.Rev(regra), new { nome = "X", categoriaId = Cliente.Id(casa) }), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await intruso.EnviarAsync(HttpMethod.Delete, rota, Cliente.Rev(regra)), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(
            await intruso.PostAsync("/api/regras", new { nome = "X", categoriaId = Cliente.Id(casa) }), HttpStatusCode.BadRequest, "referencia_invalida");
        await Cliente.ExigirAsync(await cliente.PostAsync("/api/regras", new { nome = "X" }), HttpStatusCode.BadRequest, "regra_vazia");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/categorias/{Cliente.Id(casa)}", Cliente.Rev(casa)), HttpStatusCode.Conflict, "em_uso");
        await cliente.AgirAsync(casa, "categorias", "mesclar", new { destinoId = Cliente.Id(lar) });
        Assert.Equal(Cliente.Id(lar), (await cliente.LerAsync(rota)).GetProperty("categoriaId").GetGuid());
    }

    [Fact]
    public async Task FiltroSalvoIsolaTenant()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var intruso = await servidor.NovoCliente().CadastrarAsync();
        var filtro = await dono.CriarAsync("filtros", new { nome = "Mercado", consulta = "tipo=despesa" });
        var rota = $"/api/filtros/{Cliente.Id(filtro)}";
        await Cliente.ExigirAsync(await intruso.Http.GetAsync(rota), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(
            await intruso.EnviarAsync(HttpMethod.Put, rota, Cliente.Rev(filtro), new { nome = "X", consulta = "a=b" }), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await intruso.EnviarAsync(HttpMethod.Delete, rota, Cliente.Rev(filtro)), HttpStatusCode.NotFound);
        Assert.Empty((await intruso.LerAsync("/api/filtros")).GetProperty("itens").EnumerateArray());
        await Cliente.ExigirAsync(await dono.PostAsync("/api/filtros", new { nome = "X", consulta = " " }), HttpStatusCode.BadRequest, "filtro_invalido");
        Assert.Equal("tipo=despesa", (await dono.LerAsync(rota)).Texto("consulta"));
    }

    private static string Rota(JsonElement lancamento) => $"/api/lancamentos/{Cliente.Id(lancamento)}";

    private static async Task RecusaAsync(Task<HttpResponseMessage> envio) =>
        await Cliente.ExigirAsync(await envio, HttpStatusCode.Conflict, "periodo_fechado");

    private static async Task FecharAsync(Cliente cliente, DateOnly? ate) =>
        await Cliente.ExigirAsync(await cliente.EnviarAsync(HttpMethod.Put, "/api/fechamento", null, new { ate }), HttpStatusCode.OK);
}
