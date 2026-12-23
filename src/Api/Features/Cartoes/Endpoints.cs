using Api.Infra.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Api.Features.Cartoes;

public static class Endpoints
{
    public static void MapearCartoes(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/cartoes").WithTags("Cartoes");
        grupo.MapGet("/", async ([AsParameters] Paginacao paginacao, ServicoCartoes servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ListarAsync(paginacao, cancelamento)));
        grupo.MapGet("/{id:guid}", async (Guid id, ServicoCartoes servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ObterAsync(id, cancelamento)));
        grupo.MapGet("/faturas", async (
            [AsParameters] ConsultaPeriodo consulta,
            ServicoFaturas servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ListarPeriodoAsync(consulta, cancelamento)));
        grupo.MapPost("/", CriarAsync);
        grupo.MapPut("/{id:guid}", AlterarAsync);
        grupo.MapDelete("/{id:guid}", ExcluirAsync);
        grupo.MapGet("/{id:guid}/faturas", async (
            Guid id,
            [AsParameters] ConsultaFaturas consulta,
            ServicoFaturas servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ListarAsync(id, consulta, cancelamento)));
        grupo.MapGet("/{id:guid}/faturas/{competencia}", async (
            Guid id,
            DateOnly competencia,
            ServicoFaturas servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ObterAsync(id, competencia, cancelamento)));
        grupo.MapPost("/{id:guid}/faturas/{competencia}/fechar", async (
            Guid id,
            DateOnly competencia,
            DadosFechamento dados,
            ServicoFaturas servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.FecharAsync(id, competencia, dados, cancelamento)));
        grupo.MapPost("/{id:guid}/faturas/{competencia}/reabrir", async (
            Guid id,
            DateOnly competencia,
            ServicoFaturas servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ReabrirAsync(id, competencia, cancelamento)));
    }

    private static async Task<Created<CartaoResumo>> CriarAsync(
        DadosCartao dados,
        ServicoCartoes servico,
        CancellationToken cancelamento)
    {
        var criado = await servico.CriarAsync(dados, cancelamento);
        return TypedResults.Created($"/api/cartoes/{criado.Id}", criado);
    }

    private static async Task<Ok<CartaoResumo>> AlterarAsync(
        Guid id,
        DadosCartao dados,
        [FromHeader(Name = "If-Match")] string? rev,
        ServicoCartoes servico,
        CancellationToken cancelamento) =>
        TypedResults.Ok(await servico.AlterarAsync(id, RevEsperada.Ler(rev), dados, cancelamento));

    private static async Task<NoContent> ExcluirAsync(
        Guid id,
        [FromHeader(Name = "If-Match")] string? rev,
        ServicoCartoes servico,
        CancellationToken cancelamento)
    {
        await servico.ExcluirAsync(id, RevEsperada.Ler(rev), cancelamento);
        return TypedResults.NoContent();
    }
}
