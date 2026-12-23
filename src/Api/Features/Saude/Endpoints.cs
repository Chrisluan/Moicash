using Dados;

namespace Api.Features.Saude;

public static class Endpoints
{
    public static void MapearSaude(this IEndpointRouteBuilder rotas) =>
        rotas.MapGet("/health", VerificarAsync).AllowAnonymous().ExcludeFromDescription();

    private static async Task<IResult> VerificarAsync(FinancasContexto contexto, CancellationToken cancelamento) =>
        await contexto.Database.CanConnectAsync(cancelamento)
            ? TypedResults.Ok(new RespostaSaude("ok"))
            : TypedResults.Json(new RespostaSaude("banco_indisponivel"), statusCode: StatusCodes.Status503ServiceUnavailable);
}
