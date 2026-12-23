using Microsoft.AspNetCore.Mvc;

namespace Api.Features.Copias;

public static class Endpoints
{
    private const long TamanhoMaximo = 500L * 1024 * 1024;

    public static void MapearCopias(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/copia").WithTags("Copias");
        grupo.MapGet("/", async (DateOnly? de, DateOnly? ate, ServicoCopia servico, CancellationToken cancelamento) =>
            Results.File(await servico.GerarAsync(de, ate, cancelamento), "application/zip", "financas.zip"));
        grupo.MapPost("/", async (IFormFile arquivo, ServicoRestauracao servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.RestaurarAsync(arquivo, cancelamento)))
            .DisableAntiforgery()
            .WithFormOptions(multipartBodyLengthLimit: TamanhoMaximo)
            .WithMetadata(new RequestSizeLimitAttribute(TamanhoMaximo));
    }
}
