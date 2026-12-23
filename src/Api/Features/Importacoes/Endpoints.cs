using Api.Infra.Planilhas;
using Microsoft.AspNetCore.Mvc;

namespace Api.Features.Importacoes;

public static class Endpoints
{
    private const long TamanhoMaximoRequisicao = LeitorArquivo.TamanhoMaximo + (64 * 1024);

    private static readonly Tabela Modelo = new(
        "modelo-de-importacao", ["Data", "Descrição", "Valor", "Conta", "Categoria", "Contato", "Tags", "Observação"], []);

    public static void MapearImportacoes(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/importacoes").WithTags("Importacoes");
        grupo.MapGet("/modelo", () => Modelo.ComoArquivo(FormatoPlanilha.Xlsx));
        grupo.MapPost("/previa", async (
            IFormFile arquivo,
            [FromForm] Guid? contaId,
            [FromForm] bool? inverter,
            ServicoPrevia servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.MontarAsync(arquivo, contaId, inverter ?? false, cancelamento)))
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(TamanhoMaximoRequisicao));
        grupo.MapPost("/", async (DadosImportacao dados, ServicoImportacao servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.AplicarAsync(dados, cancelamento)));
    }
}
