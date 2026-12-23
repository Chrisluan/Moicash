using Api.Features.Cadastros;
using Dominio.Transferencias;

namespace Api.Features.Transferencias;

public static class Endpoints
{
    public static void MapearTransferencias(this IEndpointRouteBuilder rotas)
    {
        rotas.MapearCadastro<ServicoTransferencias, TransferenciaProgramada, DadosTransferencia, TransferenciaResumo>("transferencias")
            .WithTags("Transferencias");
        rotas.MapGet("/transferencias/acompanhamento", async (
            DateOnly de,
            DateOnly ate,
            ServicoAplicacao servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.AcompanharAsync(de, ate, cancelamento))).WithTags("Transferencias");
        rotas.MapGet("/lancamentos/{id:guid}/transferencias", async (
            Guid id,
            ServicoAplicacao servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.SugerirAsync(id, cancelamento))).WithTags("Transferencias");
        rotas.MapPost("/lancamentos/{id:guid}/transferencias", async (
            Guid id,
            DadosAplicacao dados,
            ServicoAplicacao servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.AplicarAsync(id, dados, cancelamento))).WithTags("Transferencias");
    }
}
