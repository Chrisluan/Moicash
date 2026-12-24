using Api.Infra.Seguranca;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Features.MinhaConta;

public static class Endpoints
{
    public static void MapearConta(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/eu").WithTags("Conta");
        grupo.MapGet("/", async (ServicoConta servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.PerfilAsync(cancelamento)));
        grupo.MapGet("/sessoes", async (ServicoConta servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.SessoesAsync(cancelamento)));
        grupo.MapDelete("/sessoes/{id:guid}", EncerrarSessaoAsync);

        var sensivel = grupo.MapGroup(string.Empty).RequireRateLimiting(RegistroSeguranca.LimiteAutenticacao);
        sensivel.MapPut("/senha", TrocarSenhaAsync);
        sensivel.MapPost("/excluir", ExcluirAsync);
        sensivel.MapPost("/confirmacao-email", ReenviarAsync);
        sensivel.MapPost("/mfa/iniciar", async (DadosIniciarMfa dados, ServicoConta servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.IniciarMfaAsync(dados.Senha, cancelamento)));
        sensivel.MapPost("/mfa/ativar", async (DadosAtivarMfa dados, ServicoConta servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.AtivarMfaAsync(dados.Codigo, cancelamento)));
        sensivel.MapPost("/mfa/desativar", DesativarMfaAsync);
    }

    private static async Task<NoContent> EncerrarSessaoAsync(Guid id, ServicoConta servico, CancellationToken cancelamento)
    {
        await servico.EncerrarSessaoAsync(id, cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> TrocarSenhaAsync(
        DadosTrocaSenha dados,
        ServicoConta servico,
        CancellationToken cancelamento)
    {
        await servico.TrocarSenhaAsync(dados, cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> ExcluirAsync(
        DadosExcluirConta dados,
        ServicoExclusaoConta servico,
        CancellationToken cancelamento)
    {
        await servico.ExcluirAsync(dados, cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<Accepted> ReenviarAsync(ServicoConta servico, CancellationToken cancelamento)
    {
        await servico.ReenviarConfirmacaoAsync(cancelamento);
        return TypedResults.Accepted((string?)null);
    }

    private static async Task<NoContent> DesativarMfaAsync(
        DadosDesativarMfa dados,
        ServicoConta servico,
        CancellationToken cancelamento)
    {
        await servico.DesativarMfaAsync(dados, cancelamento);
        return TypedResults.NoContent();
    }
}
