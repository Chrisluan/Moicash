using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.Infra;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;

namespace Api.Tests;

public sealed class EsqueletoTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    [Fact]
    public async Task HealthResponde200ComBancoDisponivel()
    {
        var resposta = await servidor.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task HealthResponde503ComBancoIndisponivel()
    {
        await using var semBanco = servidor.WithWebHostBuilder(c => c.UseSetting("DB_NAME", "banco_que_nao_existe"));

        var resposta = await semBanco.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/lancamentos")]
    public async Task PaginaRespondeIndexSemCache(string rota)
    {
        var resposta = await servidor.CreateClient().GetAsync(rota);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Contains("financas", await resposta.Content.ReadAsStringAsync());
        Assert.True(resposta.Headers.CacheControl?.NoCache);
    }

    [Fact]
    public async Task AssetComHashEhImutavel()
    {
        var resposta = await servidor.CreateClient().GetAsync("/assets/app-abc123.js");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Contains("immutable", resposta.Headers.CacheControl?.ToString());
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task ApiInexistenteResponde404ComCodigo(string metodo)
    {
        var resposta = await servidor.NovoCliente().Http.SendAsync(new HttpRequestMessage(new HttpMethod(metodo), "/api/nada"));
        var problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal("rota_inexistente", problema.GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task MigrarPodeSerRepetido()
    {
        Assert.Equal(0, await Migrador.ExecutarAsync(servidor.Services));
        Assert.Equal(0, await Migrador.ExecutarAsync(servidor.Services));

        var aplicadas = await servidor.ContarAsync($"SELECT COUNT(*) FROM `{servidor.NomeBanco}`.`__EFMigrationsHistory`");
        Assert.True(aplicadas > 0);
    }

    [Fact]
    public void ChavesFicamNaPastaDeDados()
    {
        servidor.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("teste").Protect("valor");

        Assert.NotEmpty(Directory.GetFiles(Path.Combine(servidor.PastaDados, "chaves"), "*.xml"));
    }

    [Fact]
    public void BancoSemConfiguracaoImpedeInicio()
    {
        var erro = Assert.Throws<InvalidOperationException>(
            () => ConfiguracaoAmbiente.LerConexaoBanco(new ConfigurationBuilder().Build()));

        Assert.Contains("DB_HOST", erro.Message);
    }

    [Fact]
    public void PastaDeDadosAusenteImpedeInicio()
    {
        var erro = Assert.Throws<InvalidOperationException>(
            () => ConfiguracaoAmbiente.LerPastaDados(new ConfigurationBuilder().Build()));

        Assert.Contains("DATA_DIR", erro.Message);
    }

    [Fact]
    public async Task ComandoMigrarDispensaPastaDeDados()
    {
        var servidorBanco = new MySqlConnectionStringBuilder(servidor.ConexaoServidor);
        var inicio = new ProcessStartInfo("dotnet", [typeof(Program).Assembly.Location, Migrador.Comando]);
        inicio.Environment.Remove("DATA_DIR");
        inicio.Environment["DB_HOST"] = servidorBanco.Server;
        inicio.Environment["DB_PORT"] = servidorBanco.Port.ToString(CultureInfo.InvariantCulture);
        inicio.Environment["DB_NAME"] = servidor.NomeBanco;
        inicio.Environment["DB_USER"] = servidorBanco.UserID;
        inicio.Environment["DB_PASS"] = servidorBanco.Password;

        using var processo = Process.Start(inicio)!;
        await processo.WaitForExitAsync();

        Assert.Equal(0, processo.ExitCode);
    }
}
