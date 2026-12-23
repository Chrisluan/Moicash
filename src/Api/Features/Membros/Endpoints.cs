using Api.Infra.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Api.Features.Membros;

public static class Endpoints
{
    public static void MapearMembros(this IEndpointRouteBuilder rotas)
    {
        var membros = rotas.MapGroup("/membros").WithTags("Membros");
        membros.MapGet("/", async ([AsParameters] Paginacao paginacao, ServicoMembros servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ListarAsync(paginacao, cancelamento)));
        membros.MapPut("/{id:guid}", AlterarAsync);
        membros.MapDelete("/{id:guid}", RemoverAsync);

        var convites = rotas.MapGroup("/convites").WithTags("Membros");
        convites.MapGet("/", async (ServicoConvites servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ListarAsync(cancelamento)));
        convites.MapPost("/", async (DadosConvite dados, ServicoConvites servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.CriarAsync(dados, cancelamento)));
        convites.MapDelete("/{id:guid}", CancelarAsync);
        convites.MapPost("/aceitar", AceitarAsync);
    }

    private static async Task<Ok<MembroResumo>> AlterarAsync(
        Guid id,
        DadosMembro dados,
        [FromHeader(Name = "If-Match")] string? rev,
        ServicoMembros servico,
        CancellationToken cancelamento) =>
        TypedResults.Ok(await servico.AlterarAsync(id, RevEsperada.Ler(rev), dados, cancelamento));

    private static async Task<NoContent> RemoverAsync(
        Guid id,
        [FromHeader(Name = "If-Match")] string? rev,
        ServicoMembros servico,
        CancellationToken cancelamento)
    {
        await servico.RemoverAsync(id, RevEsperada.Ler(rev), cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> CancelarAsync(Guid id, ServicoConvites servico, CancellationToken cancelamento)
    {
        await servico.CancelarAsync(id, cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> AceitarAsync(DadosAceite dados, ServicoConvites servico, CancellationToken cancelamento)
    {
        await servico.AceitarAsync(dados.Token, cancelamento);
        return TypedResults.NoContent();
    }
}
