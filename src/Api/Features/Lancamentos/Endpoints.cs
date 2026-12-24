using Api.Infra.Web;
using Dominio.Lancamentos;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Api.Features.Lancamentos;

public static class Endpoints
{
    public static void MapearLancamentos(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/lancamentos").WithTags("Lancamentos");
        grupo.MapGet("/", async ([AsParameters] ConsultaLancamentos consulta, ServicoLancamentos servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ListarAsync(consulta, cancelamento)));
        grupo.MapGet("/{id:guid}", async (Guid id, ServicoLancamentos servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ObterAsync(id, cancelamento)));
        grupo.MapPost("/", CriarAsync);
        grupo.MapPut("/{id:guid}", AlterarAsync);
        grupo.MapDelete("/{id:guid}", ExcluirAsync);
        grupo.MapPost("/{id:guid}/confirmar", ConfirmarAsync);
        grupo.MapPost("/{id:guid}/desconfirmar", DesconfirmarAsync);
        grupo.MapPost("/{id:guid}/conciliar", ConciliarAsync);
        grupo.MapPost("/{id:guid}/estornar", EstornarAsync);
        grupo.MapPost("/reordenar", ReordenarAsync);
        grupo.MapPost("/lote", AplicarLoteAsync);

        rotas.MapGet("/contas/saldos", async (DateOnly? ate, ServicoExtrato servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.SaldosAsync(ate, cancelamento))).WithTags("Lancamentos");
        rotas.MapGet("/contas/{id:guid}/extrato", async (
            Guid id,
            [AsParameters] ConsultaExtrato consulta,
            ServicoExtrato servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ExtratoAsync(id, consulta, cancelamento))).WithTags("Lancamentos");
        rotas.MapGet("/contas/{id:guid}/conciliacao", async (
            Guid id,
            DateOnly ate,
            ServicoConciliacao servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ObterAsync(id, ate, cancelamento))).WithTags("Lancamentos");
        rotas.MapPost("/contas/{id:guid}/conciliacao", ConciliarLoteAsync).WithTags("Lancamentos");
    }

    private static async Task<Created<LancamentoResumo>> CriarAsync(
        DadosLancamento dados,
        ServicoLancamentos servico,
        CancellationToken cancelamento)
    {
        var criado = await servico.CriarAsync(dados, cancelamento);
        return TypedResults.Created($"/api/lancamentos/{criado.Id}", criado);
    }

    private static async Task<Ok<LancamentoResumo>> AlterarAsync(
        Guid id,
        DadosLancamento dados,
        [FromHeader(Name = "If-Match")] string? rev,
        ServicoLancamentos servico,
        CancellationToken cancelamento) =>
        TypedResults.Ok(await servico.AlterarAsync(id, RevEsperada.Ler(rev), dados, cancelamento));

    private static async Task<NoContent> ExcluirAsync(
        Guid id,
        string? escopo,
        [FromHeader(Name = "If-Match")] string? rev,
        ServicoLancamentos servico,
        CancellationToken cancelamento)
    {
        await servico.ExcluirAsync(id, RevEsperada.Ler(rev), EnumConsulta.Ler<EscopoSerie>(escopo) ?? EscopoSerie.Este, cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<LancamentoResumo>> ConfirmarAsync(
        Guid id,
        ConfirmacaoLancamento dados,
        [FromHeader(Name = "If-Match")] string? rev,
        ServicoSituacao servico,
        CancellationToken cancelamento) =>
        TypedResults.Ok(await servico.ConfirmarAsync(id, RevEsperada.Ler(rev), dados, cancelamento));

    private static async Task<Ok<LancamentoResumo>> DesconfirmarAsync(
        Guid id,
        [FromHeader(Name = "If-Match")] string? rev,
        ServicoSituacao servico,
        CancellationToken cancelamento) =>
        TypedResults.Ok(await servico.DesconfirmarAsync(id, RevEsperada.Ler(rev), cancelamento));

    private static async Task<NoContent> ConciliarAsync(
        Guid id,
        DadosConciliacao dados,
        [FromHeader(Name = "If-Match")] string? rev,
        ServicoSituacao servico,
        CancellationToken cancelamento)
    {
        await servico.ConciliarAsync(id, RevEsperada.Ler(rev), dados, cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> ConciliarLoteAsync(
        Guid id,
        DadosConciliacaoLote dados,
        ServicoConciliacao servico,
        CancellationToken cancelamento)
    {
        await servico.ConciliarAsync(id, dados, cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<LancamentoResumo>> EstornarAsync(
        Guid id,
        DadosEstorno dados,
        [FromHeader(Name = "If-Match")] string? rev,
        ServicoSituacao servico,
        CancellationToken cancelamento) =>
        TypedResults.Ok(await servico.EstornarAsync(id, RevEsperada.Ler(rev), dados, cancelamento));

    private static async Task<NoContent> ReordenarAsync(DadosOrdem dados, ServicoSituacao servico, CancellationToken cancelamento)
    {
        await servico.ReordenarAsync(dados, cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> AplicarLoteAsync(DadosLote dados, ServicoLote servico, CancellationToken cancelamento)
    {
        await servico.AplicarAsync(dados, cancelamento);
        return TypedResults.NoContent();
    }
}
