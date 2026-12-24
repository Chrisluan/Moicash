using Api.Features.Cadastros;
using Api.Infra.Planilhas;
using Api.Infra.Web;
using Dominio.Negocios;
using Microsoft.AspNetCore.Mvc;

namespace Api.Features.Negocio;

public static class Endpoints
{
    public static void MapearNegocio(this IEndpointRouteBuilder rotas)
    {
        MapearResultados(rotas.MapGroup("/negocio").WithTags("Negocio"));
        MapearPropostas(rotas.MapGroup("/propostas").WithTags("Negocio"));
        rotas.MapearCadastro<ServicoCenarios, Cenario, DadosCenario, CenarioResumo>("cenarios")
            .MapGet("/{id:guid}/projecao", async (Guid id, ServicoCenarios servico, CancellationToken cancelamento) =>
                TypedResults.Ok(await servico.ProjetarAsync(id, cancelamento)));
    }

    private static void MapearResultados(RouteGroupBuilder grupo)
    {
        grupo.MapGet("/dre", async (
            DateOnly de,
            DateOnly ate,
            bool? somenteConfirmados,
            ServicoResultados servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.DreAsync(de, ate, somenteConfirmados ?? false, cancelamento)));
        grupo.MapGet("/dre/exportar", async (
            DateOnly de,
            DateOnly ate,
            string? formato,
            ServicoResultados servico,
            CancellationToken cancelamento) =>
            (await servico.ExportarDreAsync(de, ate, cancelamento)).ComoArquivo(LerFormato(formato)));
        grupo.MapGet("/dfc", async (DateOnly de, DateOnly ate, ServicoResultados servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.DfcAsync(de, ate, cancelamento)));
        grupo.MapGet("/indicadores", async (DateOnly de, DateOnly ate, ServicoResultados servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.IndicadoresAsync(de, ate, cancelamento)));
        grupo.MapGet("/classificacao", async (ServicoContabil servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ListarAsync(cancelamento)));
        grupo.MapPut("/categorias/{id:guid}", async (
            Guid id,
            DadosClassificacaoCategoria dados,
            ServicoContabil servico,
            CancellationToken cancelamento) =>
        {
            await servico.ClassificarAsync(id, dados, cancelamento);
            return TypedResults.NoContent();
        });
        grupo.MapPut("/contas/{id:guid}", async (
            Guid id,
            DadosClassificacaoConta dados,
            ServicoContabil servico,
            CancellationToken cancelamento) =>
        {
            await servico.ClassificarContaAsync(id, dados, cancelamento);
            return TypedResults.NoContent();
        });
        grupo.MapGet("/contabil/exportar", async (
            DateOnly de,
            DateOnly ate,
            string? formato,
            ServicoContabil servico,
            CancellationToken cancelamento) =>
            (await servico.ExportarAsync(de, ate, cancelamento)).ComoArquivo(LerFormato(formato)));
    }

    private static void MapearPropostas(RouteGroupBuilder grupo)
    {
        grupo.MapGet("/", async ([AsParameters] ConsultaPropostas consulta, ServicoPropostas servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ListarAsync(consulta, cancelamento)));
        grupo.MapGet("/{id:guid}", async (Guid id, ServicoPropostas servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ObterAsync(id, cancelamento)));
        grupo.MapPost("/", async (DadosProposta dados, ServicoPropostas servico, CancellationToken cancelamento) =>
        {
            var criada = await servico.CriarAsync(dados, cancelamento);
            return TypedResults.Created($"/api/propostas/{criada.Id}", criada);
        });
        grupo.MapPut("/{id:guid}", async (
            Guid id,
            DadosProposta dados,
            [FromHeader(Name = "If-Match")] string? rev,
            ServicoPropostas servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.AlterarAsync(id, RevEsperada.Ler(rev), dados, cancelamento)));
        grupo.MapPost("/{id:guid}/situacao", async (
            Guid id,
            DadosSituacaoProposta dados,
            [FromHeader(Name = "If-Match")] string? rev,
            ServicoPropostas servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.MudarSituacaoAsync(id, RevEsperada.Ler(rev), dados.Situacao, cancelamento)));
        grupo.MapPost("/{id:guid}/vender", async (
            Guid id,
            DadosVenda dados,
            [FromHeader(Name = "If-Match")] string? rev,
            ServicoPropostas servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.VenderAsync(id, RevEsperada.Ler(rev), dados, cancelamento)));
        grupo.MapDelete("/{id:guid}", async (
            Guid id,
            [FromHeader(Name = "If-Match")] string? rev,
            ServicoPropostas servico,
            CancellationToken cancelamento) =>
        {
            await servico.ExcluirAsync(id, RevEsperada.Ler(rev), cancelamento);
            return TypedResults.NoContent();
        });
    }

    private static FormatoPlanilha LerFormato(string? formato) => EnumConsulta.Ler<FormatoPlanilha>(formato) ?? FormatoPlanilha.Xlsx;
}
