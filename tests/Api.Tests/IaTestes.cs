using System.Net;
using System.Text;
using System.Text.Json;
using Api.Features.Ia;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests;

public sealed class IaTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private const string Chave = "chave-de-teste-0123456789";

    [Fact]
    public async Task GeraDicasSemEnviarDescricoesNemContasEGuardaAChaveCifrada()
    {
        var google = new GoogleFalso();
        using var fabrica = servidor.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddHttpClient<ClienteIa>().ConfigurePrimaryHttpMessageHandler(() => google)));
        var cliente = new Cliente(
            fabrica.CreateDefaultClient(new Uri("https://localhost"), new Microsoft.AspNetCore.Mvc.Testing.Handlers.CookieContainerHandler()),
            null);
        await cliente.CadastrarAsync();
        var banco = await cliente.CriarContaAsync("Banco secreto");
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(10_000)));

        await Cliente.ExigirAsync(await cliente.PostAsync("/api/ia/dicas", new { }), HttpStatusCode.BadRequest);
        await Cliente.ExigirAsync(await cliente.EnviarAsync(HttpMethod.Put, "/api/ia/chave", corpo: new { chave = Chave }), HttpStatusCode.NoContent);
        Assert.True((await cliente.LerAsync("/api/ia")).GetProperty("configurada").GetBoolean());
        Assert.Equal(0, await servidor.ContarAsync(
            $"SELECT COUNT(*) FROM `{servidor.NomeBanco}`.tenant WHERE chave_ia LIKE '%{Chave}%'"));

        var resposta = await cliente.PostAsync("/api/ia/dicas", new { });
        await Cliente.ExigirAsync(resposta, HttpStatusCode.OK);
        using var dicas = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("Poupe", dicas.RootElement.GetProperty("momento")[0].GetProperty("titulo").GetString());
        Assert.Equal(Chave, google.Chave);
        Assert.Contains("previsaoPorMes", google.Corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("Banco secreto", google.Corpo, StringComparison.Ordinal);

        google.Status = HttpStatusCode.Forbidden;
        await Cliente.ExigirAsync(await cliente.PostAsync("/api/ia/dicas", new { }), HttpStatusCode.BadRequest);
    }

    private sealed class GoogleFalso : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public string? Chave { get; private set; }

        public string Corpo { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Chave = request.Headers.GetValues("x-goog-api-key").Single();
            Corpo = await request.Content!.ReadAsStringAsync(cancellationToken);
            var texto = JsonSerializer.Serialize(new { momento = new[] { new { titulo = "Poupe", texto = "Guarde a sobra" } }, gerais = Array.Empty<object>() });
            var corpo = JsonSerializer.Serialize(new { candidates = new[] { new { content = new { parts = new[] { new { text = texto } } } } } });
            return new HttpResponseMessage(Status) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };
        }
    }
}
