namespace Api.Features.Sincronizacao;

public static class Endpoints
{
    public static void MapearSincronizacao(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/sync").WithTags("Sincronizacao");
        grupo.MapGet("/", async ([AsParameters] ConsultaMudancas consulta, ServicoSync servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.MudancasAsync(consulta, cancelamento)));
        grupo.MapPost("/", async (LoteSync lote, ServicoSync servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.AplicarAsync(lote, cancelamento)));
    }
}
