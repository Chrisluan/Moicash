using System.Net;
using System.Net.Http.Headers;
using Dominio.Acesso;
using Microsoft.AspNetCore.Hosting;

namespace Api.Tests;

public sealed class AutenticacaoTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    [Fact]
    public async Task CadastroEntraECriaEspacoComoDono()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();

        var perfil = await cliente.LerAsync("/api/eu");

        Assert.Equal(cliente.Email, perfil.GetProperty("email").GetString());
        Assert.Equal("dono", perfil.GetProperty("espacoAtual").GetProperty("papel").GetString());
        Assert.False(perfil.GetProperty("emailConfirmado").GetBoolean());
    }

    [Fact]
    public async Task EmailRepetidoEhRecusado()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var dados = new
        {
            nome = "Outra",
            email = cliente.Email.ToUpperInvariant(),
            senha = Cliente.Senha,
            nomeEspaco = "E",
            tipoEspaco = "pessoal",
        };

        await Cliente.ExigirAsync(
            await servidor.NovoCliente().PostAsync("/api/auth/cadastrar", dados), HttpStatusCode.Conflict, "email_em_uso");
    }

    [Fact]
    public async Task DadosInvalidosResponde400ComCodigo() =>
        await Cliente.ExigirAsync(
            await servidor.NovoCliente().PostAsync("/api/auth/recuperar-senha", new { email = "x" }),
            HttpStatusCode.BadRequest,
            "requisicao_invalida");

    [Fact]
    public async Task EscritaSemCabecalhoAppEhRecusada()
    {
        var cliente = servidor.NovoCliente();
        cliente.Http.DefaultRequestHeaders.Remove("X-App");

        await Cliente.ExigirAsync(
            await cliente.EntrarAsync("a@b.com"), HttpStatusCode.BadRequest, "cabecalho_app_ausente");
    }

    [Fact]
    public async Task CookieEhProtegido()
    {
        var conta = await servidor.NovoCliente().CadastrarAsync();
        var http = servidor.CreateDefaultClient(new Uri("https://localhost"));

        var resposta = await new Cliente(http).EntrarAsync(conta.Email);
        var cookie = resposta.Headers.GetValues("Set-Cookie").Single();

        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SairInvalidaSessao()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        await Cliente.ExigirAsync(await cliente.PostAsync("/api/auth/sair"), HttpStatusCode.NoContent);

        await Cliente.ExigirAsync(await cliente.Http.GetAsync("/api/eu"), HttpStatusCode.Unauthorized, "nao_autenticado");
    }

    [Fact]
    public async Task MuitasFalhasBloqueiamAConta()
    {
        var conta = await servidor.NovoCliente().CadastrarAsync();
        var outro = servidor.NovoCliente();
        for (var i = 0; i < 10; i++)
        {
            await Cliente.ExigirAsync(
                await outro.EntrarAsync(conta.Email, "errada"), HttpStatusCode.Unauthorized, "credenciais_invalidas");
        }

        await Cliente.ExigirAsync(await outro.EntrarAsync(conta.Email), HttpStatusCode.TooManyRequests, "conta_bloqueada");
    }

    [Fact]
    public async Task RecuperacaoTrocaSenhaUmaVezEEncerraSessoes()
    {
        var conta = await servidor.NovoCliente().CadastrarAsync();
        var outro = servidor.NovoCliente();
        await Cliente.ExigirAsync(
            await outro.PostAsync("/api/auth/recuperar-senha", new { email = conta.Email }), HttpStatusCode.Accepted);
        var token = servidor.Emails.UltimoToken(conta.Email, "/redefinir-senha");
        var dados = new { token, novaSenha = "outra-senha-segura" };

        await Cliente.ExigirAsync(await outro.PostAsync("/api/auth/redefinir-senha", dados), HttpStatusCode.NoContent);

        await Cliente.ExigirAsync(
            await outro.PostAsync("/api/auth/redefinir-senha", dados), HttpStatusCode.BadRequest, "token_invalido");
        await Cliente.ExigirAsync(await conta.Http.GetAsync("/api/eu"), HttpStatusCode.Unauthorized);
        await Cliente.ExigirAsync(await outro.EntrarAsync(conta.Email), HttpStatusCode.Unauthorized);
        await Cliente.ExigirAsync(await outro.EntrarAsync(conta.Email, "outra-senha-segura"), HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task RecuperacaoNaoRevelaContaInexistente() =>
        await Cliente.ExigirAsync(
            await servidor.NovoCliente().PostAsync("/api/auth/recuperar-senha", new { email = "ninguem@teste.com" }),
            HttpStatusCode.Accepted);

    [Fact]
    public async Task ConfirmacaoMarcaEmail()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var token = servidor.Emails.UltimoToken(cliente.Email, "/confirmar-email");
        await Cliente.ExigirAsync(
            await cliente.PostAsync("/api/auth/redefinir-senha", new { token, novaSenha = "outra-senha-segura" }),
            HttpStatusCode.BadRequest);

        await Cliente.ExigirAsync(await cliente.PostAsync("/api/auth/confirmar-email", new { token }), HttpStatusCode.NoContent);

        Assert.True((await cliente.LerAsync("/api/eu")).GetProperty("emailConfirmado").GetBoolean());
    }

    [Fact]
    public async Task TrocaDeSenhaMantemSomenteSessaoAtual()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var outra = servidor.NovoCliente();
        await outra.EntrarAsync(cliente.Email);

        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(
                HttpMethod.Put, "/api/eu/senha", corpo: new { senhaAtual = Cliente.Senha, novaSenha = "outra-senha-segura" }),
            HttpStatusCode.NoContent);

        await Cliente.ExigirAsync(await cliente.Http.GetAsync("/api/eu"), HttpStatusCode.OK);
        await Cliente.ExigirAsync(await outra.Http.GetAsync("/api/eu"), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task MfaExigeCodigoENaoAceitaReuso()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var iniciado = await Cliente.CorpoAsync(await cliente.PostAsync("/api/eu/mfa/iniciar", new { senha = Cliente.Senha }));
        var segredo = DecodificarBase32(iniciado.GetProperty("segredo").GetString()!);
        var codigo = Totp.Calcular(segredo, Totp.PassoEm(DateTimeOffset.UtcNow));
        var ativacao = await cliente.PostAsync("/api/eu/mfa/ativar", new { codigo });
        await Cliente.ExigirAsync(ativacao, HttpStatusCode.OK);
        var recuperacao = (await Cliente.CorpoAsync(ativacao)).GetProperty("codigosRecuperacao")[0].GetString();
        var outra = servidor.NovoCliente();

        await Cliente.ExigirAsync(await outra.EntrarAsync(cliente.Email), HttpStatusCode.Unauthorized, "mfa_necessario");
        await Cliente.ExigirAsync(
            await outra.EntrarAsync(cliente.Email, codigoMfa: codigo), HttpStatusCode.Unauthorized, "mfa_invalido");
        await Cliente.ExigirAsync(
            await outra.EntrarAsync(cliente.Email, codigoMfa: recuperacao), HttpStatusCode.NoContent);
        await Cliente.ExigirAsync(
            await outra.EntrarAsync(cliente.Email, codigoMfa: recuperacao), HttpStatusCode.Unauthorized, "mfa_invalido");
        var proximo = Totp.Calcular(segredo, Totp.PassoEm(DateTimeOffset.UtcNow) + 1);
        await Cliente.ExigirAsync(
            await outra.EntrarAsync(cliente.Email, codigoMfa: proximo), HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ReusoDeRefreshRevogaSessaoMobile()
    {
        var conta = await servidor.NovoCliente().CadastrarAsync();
        var mobile = servidor.NovoCliente();
        var tokens = await Cliente.CorpoAsync(
            await mobile.PostAsync("/api/auth/mobile/entrar", new { email = conta.Email, senha = Cliente.Senha }));
        var primeiro = new { refreshToken = tokens.GetProperty("refreshToken").GetString() };
        var renovados = await Cliente.CorpoAsync(await mobile.PostAsync("/api/auth/mobile/renovar", primeiro));
        mobile.Http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", renovados.GetProperty("accessToken").GetString());
        await Cliente.ExigirAsync(await mobile.Http.GetAsync("/api/eu"), HttpStatusCode.OK);

        await Cliente.ExigirAsync(
            await mobile.PostAsync("/api/auth/mobile/renovar", primeiro), HttpStatusCode.Unauthorized, "refresh_invalido");

        await Cliente.ExigirAsync(await mobile.Http.GetAsync("/api/eu"), HttpStatusCode.Unauthorized);
        await Cliente.ExigirAsync(
            await mobile.PostAsync(
                "/api/auth/mobile/renovar", new { refreshToken = renovados.GetProperty("refreshToken").GetString() }),
            HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task LoginTemLimitePorOrigem()
    {
        await using var limitado = servidor.WithWebHostBuilder(c => c.UseSetting("LIMITE_AUTENTICACAO", "2"));
        var cliente = new Cliente(limitado.CreateClient());
        await cliente.EntrarAsync("a@b.com");
        await cliente.EntrarAsync("a@b.com");

        await Cliente.ExigirAsync(
            await cliente.EntrarAsync("a@b.com"), HttpStatusCode.TooManyRequests, "muitas_tentativas");
    }

    private static byte[] DecodificarBase32(string texto)
    {
        const string alfabeto = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = string.Concat(texto.Select(c => Convert.ToString(alfabeto.IndexOf(c, StringComparison.Ordinal), 2).PadLeft(5, '0')));
        return [.. bits.Chunk(8).Where(b => b.Length == 8).Select(b => Convert.ToByte(new string(b), 2))];
    }
}
