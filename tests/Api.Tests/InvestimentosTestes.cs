using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Api.Tests;

public sealed class InvestimentosTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private static readonly DateOnly Hoje = Lancar.Hoje;

    [Fact]
    public async Task CarteiraSomaCotacaoProventosEAlocacao()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var acao = await AtivoAsync(cliente, "Vale", "acao", "vale3");
        var fundo = await AtivoAsync(cliente, "Fundo DI", "fundo");
        await cliente.CriarAsync("operacoes", Operacao(acao, "compra", Hoje.AddDays(-5), "100", 600_000));
        await cliente.CriarAsync("operacoes", Operacao(acao, "dividendo", Hoje.AddDays(-2), null, 5_000));
        await cliente.CriarAsync("operacoes", Operacao(fundo, "compra", Hoje.AddDays(-5), "1", 400_000));
        await PutAsync(cliente, "cotacoes", new { cotacoes = new[] { new { ativoId = acao, data = Hoje, valor = "66.00" } } });
        await PutAsync(cliente, "alvos", new { alvos = new[] { new { classe = "acao", percentual = 5_000 }, new { classe = "fundo", percentual = 5_000 } } });

        var carteira = await cliente.LerAsync("/api/investimentos/carteira");

        Assert.Equal(1_060_000, carteira.GetProperty("valorCentavos").GetInt64());
        Assert.Equal(60_000, carteira.GetProperty("resultadoCentavos").GetInt64());
        Assert.Equal(5_000, carteira.GetProperty("proventosCentavos").GetInt64());
        Assert.Equal("VALE3", carteira.GetProperty("itens")[0].GetProperty("codigo").GetString());
        Assert.Equal("60", carteira.GetProperty("itens")[0].GetProperty("precoMedio").GetString());
        Assert.Equal(-130_000, carteira.GetProperty("alocacao")[0].GetProperty("ajusteCentavos").GetInt64());
        var desempenho = await cliente.LerAsync($"/api/investimentos/desempenho?de={Hoje.AddMonths(-3):yyyy-MM-dd}&ate={Hoje:yyyy-MM-dd}");
        Assert.Equal(1_060_000, desempenho.GetProperty("meses").EnumerateArray().Last().GetProperty("valorCentavos").GetInt64());
        Assert.True(desempenho.GetProperty("retorno").GetInt32() > 0);
    }

    [Fact]
    public async Task HistoricoNaoPodeFicarSemQuantidade()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var acao = await AtivoAsync(cliente, "Vale", "acao");
        var compra = await cliente.CriarAsync("operacoes", Operacao(acao, "compra", Hoje.AddDays(-5), "100", 600_000));
        await cliente.CriarAsync("operacoes", Operacao(acao, "venda", Hoje.AddDays(-1), "60", 500_000));

        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/operacoes/{Cliente.Id(compra)}", Cliente.Rev(compra)),
            HttpStatusCode.BadRequest,
            "quantidade_insuficiente");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(
                HttpMethod.Put, $"/api/operacoes/{Cliente.Id(compra)}", Cliente.Rev(compra), Operacao(acao, "compra", Hoje.AddDays(-5), "50", 300_000)),
            HttpStatusCode.BadRequest,
            "quantidade_insuficiente");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, $"/api/ativos/{acao}", Cliente.Rev(await cliente.LerAsync($"/api/ativos/{acao}")), new { nome = "Vale", classe = "fii" }),
            HttpStatusCode.Conflict,
            "em_uso");
        var dolar = Cliente.Id(await cliente.CriarAsync("ativos", new { nome = "Apple", classe = "exterior", moeda = "USD" }));
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Post, "/api/operacoes", null, Operacao(dolar, "compra", Hoje, "1", 10_000)),
            HttpStatusCode.BadRequest,
            "cambio_ausente");
        Assert.Equal(2, (await cliente.LerAsync("/api/operacoes")).GetProperty("itens").GetArrayLength());
    }

    [Fact]
    public async Task ImpostoSaiDasOperacoesEExporta()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var etf = await AtivoAsync(cliente, "Bova", "etf", "BOVA11");
        await cliente.CriarAsync("operacoes", Operacao(etf, "compra", new DateOnly(2024, 11, 4), "100", 1_000_000));
        await cliente.CriarAsync("operacoes", Operacao(etf, "venda", new DateOnly(2025, 3, 10), "50", 600_000));

        var ano = await cliente.LerAsync("/api/investimentos/imposto/2025");

        Assert.Equal(15_000, ano.GetProperty("meses")[2].GetProperty("darfBolsaCentavos").GetInt64());
        var bem = ano.GetProperty("bens")[0];
        Assert.Equal((1_000_000, 500_000), (bem.GetProperty("custoAnteriorCentavos").GetInt64(), bem.GetProperty("custoCentavos").GetInt64()));
        var arquivo = await cliente.EnviarAsync(HttpMethod.Get, "/api/investimentos/imposto/2025/exportar?formato=csv");
        Assert.Contains("DARF 6015", await arquivo.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportacaoVoltaPelaPreviaEReconheceRepetidas()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var acao = await AtivoAsync(cliente, "Vale", "acao", "VALE3");
        await cliente.CriarAsync("operacoes", Operacao(acao, "compra", Hoje, "1.5", 600_000));
        var exportada = await (await cliente.EnviarAsync(HttpMethod.Get, "/api/operacoes/exportar?formato=csv")).Content.ReadAsByteArrayAsync();

        var repetida = (await PreviaAsync(cliente, exportada)).GetProperty("linhas")[0];
        var nova = (await PreviaAsync(cliente, Encoding.UTF8.GetBytes("Data;Código;Tipo;Quantidade;Valor\n01/02/2025;VALE3;Venda;1,5;700,00\n")))
            .GetProperty("linhas")[0];

        Assert.True(repetida.GetProperty("jaExiste").GetBoolean());
        Assert.Equal("1.5", repetida.GetProperty("quantidade").GetString());
        Assert.False(nova.GetProperty("jaExiste").GetBoolean());
        Assert.Equal(acao, nova.GetProperty("ativoId").GetGuid());
        Assert.Equal(70_000, nova.GetProperty("valorCentavos").GetInt64());
    }

    [Fact]
    public async Task CopiaCompletaLevaInvestimentosSemRepetir()
    {
        var origem = await servidor.NovoCliente().CadastrarAsync();
        var acao = await AtivoAsync(origem, "Vale", "acao", "VALE3");
        await origem.CriarAsync("operacoes", Operacao(acao, "compra", Hoje.AddDays(-1), "100", 600_000));
        await PutAsync(origem, "cotacoes", new { cotacoes = new[] { new { ativoId = acao, data = Hoje, valor = "70" } } });
        await PutAsync(origem, "alvos", new { alvos = new[] { new { classe = "acao", percentual = 10_000 } } });
        var copia = await origem.Http.GetByteArrayAsync(new Uri("/api/copia", UriKind.Relative));
        var destino = await servidor.NovoCliente().CadastrarAsync();
        await AtivoAsync(destino, "VALE ON", "acao", "VALE3");

        for (var vez = 0; vez < 2; vez++)
        {
            var resposta = await destino.Http.PostAsync(
                "/api/copia", new MultipartFormDataContent { { new ByteArrayContent(copia), "arquivo", "moicash.zip" } });
            await Cliente.ExigirAsync(resposta, HttpStatusCode.OK);
        }

        var carteira = await destino.LerAsync("/api/investimentos/carteira");
        var item = Assert.Single(carteira.GetProperty("itens").EnumerateArray());
        Assert.Equal(("VALE ON", 700_000), (item.GetProperty("nome").GetString(), item.GetProperty("valorCentavos").GetInt64()));
        Assert.Equal(10_000, carteira.GetProperty("alocacao")[0].GetProperty("alvo").GetInt32());
    }

    [Fact]
    public async Task OutroEspacoNaoEnxergaNemUsaInvestimentos()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var acao = await AtivoAsync(dono, "Vale", "acao", "VALE3");
        var operacao = await dono.CriarAsync("operacoes", Operacao(acao, "compra", new DateOnly(2025, 1, 6), "100", 600_000));
        await PutAsync(dono, "alvos", new { alvos = new[] { new { classe = "acao", percentual = 10_000 } } });
        var outro = await servidor.NovoCliente().CadastrarAsync();
        var dados = Operacao(acao, "compra", Hoje, "1", 100);
        var id = Cliente.Id(operacao);

        await Cliente.ExigirAsync(await outro.EnviarAsync(HttpMethod.Get, $"/api/ativos/{acao}"), HttpStatusCode.NotFound, "nao_encontrado");
        await Cliente.ExigirAsync(
            await outro.EnviarAsync(HttpMethod.Put, $"/api/ativos/{acao}", 1, new { nome = "X", classe = "acao" }),
            HttpStatusCode.NotFound,
            "nao_encontrado");
        await Cliente.ExigirAsync(
            await outro.EnviarAsync(HttpMethod.Put, $"/api/operacoes/{id}", 1, dados), HttpStatusCode.NotFound, "nao_encontrado");
        await Cliente.ExigirAsync(
            await outro.EnviarAsync(HttpMethod.Delete, $"/api/operacoes/{id}", 1), HttpStatusCode.NotFound, "nao_encontrado");
        await Cliente.ExigirAsync(
            await outro.EnviarAsync(HttpMethod.Post, "/api/operacoes", null, dados), HttpStatusCode.BadRequest, "referencia_invalida");
        await Cliente.ExigirAsync(
            await outro.EnviarAsync(HttpMethod.Post, "/api/operacoes/lote", null, new { operacoes = new[] { dados } }),
            HttpStatusCode.BadRequest,
            "referencia_invalida");
        await Cliente.ExigirAsync(
            await outro.EnviarAsync(
                HttpMethod.Put, "/api/investimentos/cotacoes", null, new { cotacoes = new[] { new { ativoId = acao, data = Hoje, valor = "1" } } }),
            HttpStatusCode.BadRequest,
            "referencia_invalida");
        Assert.Equal(0, (await outro.LerAsync("/api/operacoes")).GetProperty("itens").GetArrayLength());
        var carteira = await outro.LerAsync("/api/investimentos/carteira");
        Assert.Equal(0, carteira.GetProperty("itens").GetArrayLength() + carteira.GetProperty("alocacao").GetArrayLength());
        Assert.Equal(0, (await outro.LerAsync("/api/investimentos/imposto/2025")).GetProperty("bens").GetArrayLength());
        Assert.Equal(
            0,
            (await outro.LerAsync($"/api/investimentos/desempenho?de={Hoje:yyyy-MM-dd}&ate={Hoje:yyyy-MM-dd}")).GetProperty("meses").GetArrayLength());
        var exportada = await outro.EnviarAsync(HttpMethod.Get, "/api/operacoes/exportar?formato=csv");
        Assert.DoesNotContain("VALE3", await exportada.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        var previa = await PreviaAsync(outro, Encoding.UTF8.GetBytes("Data;Código;Tipo;Quantidade;Valor\n01/02/2025;VALE3;Venda;1;7,00\n"));
        Assert.Equal(JsonValueKind.Null, previa.GetProperty("linhas")[0].GetProperty("ativoId").ValueKind);
    }

    private static object Operacao(Guid ativo, string tipo, DateOnly data, string? quantidade, long valor) =>
        new { ativoId = ativo, tipo, data, quantidade, valorCentavos = valor };

    private static async Task<Guid> AtivoAsync(Cliente cliente, string nome, string classe, string? codigo = null) =>
        Cliente.Id(await cliente.CriarAsync("ativos", new { nome, classe, codigo }));

    private static async Task PutAsync(Cliente cliente, string recurso, object dados) =>
        Assert.Equal(HttpStatusCode.NoContent, (await cliente.EnviarAsync(HttpMethod.Put, $"/api/investimentos/{recurso}", null, dados)).StatusCode);

    private static async Task<JsonElement> PreviaAsync(Cliente cliente, byte[] conteudo)
    {
        var arquivo = new ByteArrayContent(conteudo);
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        using var formulario = new MultipartFormDataContent { { arquivo, "arquivo", "nota.csv" } };
        var resposta = await cliente.Http.PostAsync("/api/investimentos/notas/previa", formulario);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
    }
}
