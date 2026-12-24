using System.Globalization;
using Api.Infra;
using Api.Infra.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;

namespace Api.Tests;

public sealed class ServidorTeste : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string pasta = Directory.CreateTempSubdirectory("financas-teste-").FullName;

    public string NomeBanco { get; } = $"teste_{Guid.NewGuid():N}";

    public string EmailAdmin { get; } = "admin@teste.com";

    public EmailsCapturados Emails { get; } = new();

    public string PastaDados => Path.Combine(pasta, "dados");

    public string ConexaoServidor { get; } = new MySqlConnectionStringBuilder
    {
        Server = Variavel("TESTE_DB_HOST"),
        Port = uint.Parse(Variavel("TESTE_DB_PORT"), CultureInfo.InvariantCulture),
        UserID = Variavel("TESTE_DB_USER"),
        Password = Environment.GetEnvironmentVariable("TESTE_DB_PASS") ?? string.Empty,
    }.ConnectionString;

    public async Task InitializeAsync()
    {
        var web = Directory.CreateDirectory(Path.Combine(pasta, "web"));
        Directory.CreateDirectory(Path.Combine(web.FullName, "assets"));
        await File.WriteAllTextAsync(Path.Combine(web.FullName, "index.html"), "<html>financas</html>");
        await File.WriteAllTextAsync(Path.Combine(web.FullName, "assets", "app-abc123.js"), "export {}");
        await ExecutarAsync($"CREATE DATABASE `{NomeBanco}`");
        Assert.Equal(0, await Migrador.ExecutarAsync(Services));
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await ExecutarAsync($"DROP DATABASE IF EXISTS `{NomeBanco}`");
        await base.DisposeAsync();
        Directory.Delete(pasta, true);
    }

    public async Task<long> ContarAsync(string consulta)
    {
        await using var conexao = new MySqlConnection(ConexaoServidor);
        await conexao.OpenAsync();
        await using var comando = new MySqlCommand(consulta, conexao);
        return Convert.ToInt64(await comando.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    public Cliente NovoCliente(string? email = null) =>
        new(CreateDefaultClient(new Uri("https://localhost"), new CookieContainerHandler()), email);

    public async Task<Cliente> AdministradorAsync()
    {
        var cliente = NovoCliente(EmailAdmin);
        if (await ContarAsync($"SELECT COUNT(*) FROM `{NomeBanco}`.usuario WHERE email = '{EmailAdmin}'") > 0)
        {
            await Cliente.ExigirAsync(await cliente.EntrarAsync(EmailAdmin), System.Net.HttpStatusCode.NoContent);
            return cliente;
        }

        await cliente.CadastrarAsync();
        var token = Emails.UltimoToken(EmailAdmin, "/confirmar-email");
        await Cliente.ExigirAsync(await cliente.PostAsync("/api/auth/confirmar-email", new { token }), System.Net.HttpStatusCode.NoContent);
        return cliente;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var servidor = new MySqlConnectionStringBuilder(ConexaoServidor);
        builder.UseEnvironment("Production");
        builder.UseSetting(WebHostDefaults.WebRootKey, Path.Combine(pasta, "web"));
        builder.UseSetting("DB_HOST", servidor.Server);
        builder.UseSetting("DB_PORT", servidor.Port.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("DB_NAME", NomeBanco);
        builder.UseSetting("DB_USER", servidor.UserID);
        builder.UseSetting("DB_PASS", servidor.Password);
        builder.UseSetting("DATA_DIR", PastaDados);
        builder.UseSetting("LIMITE_AUTENTICACAO", "100000");
        builder.UseSetting("ADMIN_EMAILS", EmailAdmin);
        builder.ConfigureTestServices(servicos => servicos.AddSingleton<IEnviadorEmail>(Emails));
    }

    public async Task ExecutarAsync(string sql)
    {
        await using var conexao = new MySqlConnection(ConexaoServidor);
        await conexao.OpenAsync();
        await using var comando = new MySqlCommand(sql, conexao);
        await comando.ExecuteNonQueryAsync();
    }

    private static string Variavel(string nome) =>
        Environment.GetEnvironmentVariable(nome)
        ?? throw new InvalidOperationException($"Defina {nome} apontando para um MySQL de teste");
}
