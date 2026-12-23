using Api.Infra.Email;
using Api.Infra.Seguranca;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Features.Autenticacao;

public static class Endpoints
{
    public static void MapearAutenticacao(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/auth").WithTags("Autenticacao");
        grupo.MapGet("/opcoes", (IEnviadorEmail email) => TypedResults.Ok(new OpcoesAutenticacao(email.UrlApp is not null))).AllowAnonymous();
        grupo.MapPost("/sair", SairAsync);

        var publico = grupo.MapGroup(string.Empty).AllowAnonymous().RequireRateLimiting(RegistroSeguranca.LimiteAutenticacao);
        publico.MapPost("/cadastrar", CadastrarAsync);
        publico.MapPost("/entrar", EntrarAsync);
        publico.MapPost("/mobile/entrar", EntrarMobileAsync);
        publico.MapPost("/mobile/renovar", RenovarAsync);
        publico.MapPost("/recuperar-senha", RecuperarAsync);
        publico.MapPost("/redefinir-senha", RedefinirAsync);
        publico.MapPost("/confirmar-email", ConfirmarAsync);
    }

    private static async Task<NoContent> CadastrarAsync(
        DadosCadastro dados,
        ServicoAutenticacao servico,
        HttpContext http,
        CancellationToken cancelamento)
    {
        await servico.CadastrarAsync(dados, http.Connection.RemoteIpAddress?.ToString(), cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> EntrarAsync(
        DadosEntrada dados,
        ServicoCredenciais credenciais,
        ServicoSessao sessoes,
        CancellationToken cancelamento)
    {
        var usuario = await credenciais.ValidarAsync(dados.Email, dados.Senha, dados.CodigoMfa, cancelamento);
        await sessoes.IniciarWebAsync(usuario.Id, cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<TokensMobile>> EntrarMobileAsync(
        DadosEntrada dados,
        ServicoCredenciais credenciais,
        ServicoSessao sessoes,
        CancellationToken cancelamento)
    {
        var usuario = await credenciais.ValidarAsync(dados.Email, dados.Senha, dados.CodigoMfa, cancelamento);
        return TypedResults.Ok(await sessoes.IniciarMobileAsync(usuario.Id, cancelamento));
    }

    private static async Task<Ok<TokensMobile>> RenovarAsync(
        DadosRenovacao dados,
        ServicoSessao sessoes,
        CancellationToken cancelamento) =>
        TypedResults.Ok(await sessoes.RenovarAsync(dados.RefreshToken, cancelamento));

    private static async Task<Accepted> RecuperarAsync(
        DadosRecuperacao dados,
        ServicoAutenticacao servico,
        CancellationToken cancelamento)
    {
        await servico.RecuperarSenhaAsync(dados.Email, cancelamento);
        return TypedResults.Accepted((string?)null);
    }

    private static async Task<NoContent> RedefinirAsync(
        DadosRedefinicao dados,
        ServicoAutenticacao servico,
        CancellationToken cancelamento)
    {
        await servico.RedefinirSenhaAsync(dados, cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> ConfirmarAsync(
        DadosConfirmacao dados,
        ServicoAutenticacao servico,
        CancellationToken cancelamento)
    {
        await servico.ConfirmarEmailAsync(dados.Token, cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> SairAsync(
        SessaoAtual sessao,
        ServicoSessao sessoes,
        HttpContext http,
        CancellationToken cancelamento)
    {
        await sessoes.RevogarAsync(sessao.Id, cancelamento);
        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return TypedResults.NoContent();
    }
}
