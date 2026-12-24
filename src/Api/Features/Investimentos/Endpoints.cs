using Api.Features.Cadastros;
using Api.Features.Importacoes;
using Api.Infra.Planilhas;
using Api.Infra.Web;
using Dominio.Investimentos;
using Microsoft.AspNetCore.Mvc;

namespace Api.Features.Investimentos;

public static class Endpoints
{
    private const long TamanhoMaximoRequisicao = LeitorArquivo.TamanhoMaximo + (64 * 1024);

    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(20);

    public static void AdicionarInvestimentos(this IServiceCollection servicos)
    {
        servicos.AddScoped<ServicoAtivos>();
        servicos.AddScoped<ServicoOperacoes>();
        servicos.AddScoped<ServicoCarteira>();
        servicos.AddScoped<ServicoImpostoInvestimentos>();
        servicos.AddScoped<ServicoNota>();
        servicos.AddHttpClient<FonteIndices>((provedor, http) =>
        {
            var url = provedor.GetRequiredService<IConfiguration>()["BCB_URL"];
            http.BaseAddress = string.IsNullOrWhiteSpace(url) ? null : new Uri(url.TrimEnd('/') + "/");
            http.Timeout = Limite;
        });
    }

    public static void MapearInvestimentos(this IEndpointRouteBuilder rotas)
    {
        rotas.MapearCadastro<ServicoAtivos, Ativo, DadosAtivo, AtivoResumo>("ativos");
        MapearOperacoes(rotas.MapGroup("/operacoes").WithTags("Investimentos"));
        var grupo = rotas.MapGroup("/investimentos").WithTags("Investimentos");
        grupo.MapGet("/carteira", async (ServicoCarteira servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ObterAsync(cancelamento)));
        grupo.MapGet("/desempenho", async (DateOnly de, DateOnly ate, ServicoCarteira servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.DesempenhoAsync(de, ate, cancelamento)));
        grupo.MapPut("/cotacoes", async (DadosCotacoes dados, ServicoCarteira servico, CancellationToken cancelamento) =>
        {
            await servico.CotarAsync(dados, cancelamento);
            return TypedResults.NoContent();
        });
        grupo.MapPut("/alvos", async (DadosAlvos dados, ServicoCarteira servico, CancellationToken cancelamento) =>
        {
            await servico.DefinirAlvosAsync(dados, cancelamento);
            return TypedResults.NoContent();
        });
        grupo.MapGet("/imposto/{ano:int}", async (int ano, ServicoImpostoInvestimentos servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ApurarAsync(ano, cancelamento)));
        grupo.MapGet("/imposto/{ano:int}/exportar", async (
            int ano,
            string? formato,
            ServicoImpostoInvestimentos servico,
            CancellationToken cancelamento) => (await servico.ExportarAsync(ano, cancelamento)).ComoArquivo(LerFormato(formato)));
        grupo.MapPost("/notas/previa", async (IFormFile arquivo, ServicoNota servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.LerAsync(arquivo, cancelamento)))
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(TamanhoMaximoRequisicao));
    }

    private static void MapearOperacoes(RouteGroupBuilder grupo)
    {
        grupo.MapGet("/", async ([AsParameters] ConsultaOperacoes consulta, ServicoOperacoes servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ListarAsync(consulta, cancelamento)));
        grupo.MapGet("/exportar", async (string? formato, ServicoOperacoes servico, CancellationToken cancelamento) =>
            (await servico.ExportarAsync(cancelamento)).ComoArquivo(LerFormato(formato)));
        grupo.MapPost("/", async (DadosOperacao dados, ServicoOperacoes servico, CancellationToken cancelamento) =>
        {
            var criada = await servico.CriarAsync(dados, cancelamento);
            return TypedResults.Created($"/api/operacoes/{criada.Id}", criada);
        });
        grupo.MapPost("/lote", async (DadosLoteOperacoes dados, ServicoOperacoes servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.CriarLoteAsync(dados, cancelamento)));
        grupo.MapPut("/{id:guid}", async (
            Guid id,
            DadosOperacao dados,
            [FromHeader(Name = "If-Match")] string? rev,
            ServicoOperacoes servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.AlterarAsync(id, RevEsperada.Ler(rev), dados, cancelamento)));
        grupo.MapDelete("/{id:guid}", async (
            Guid id,
            [FromHeader(Name = "If-Match")] string? rev,
            ServicoOperacoes servico,
            CancellationToken cancelamento) =>
        {
            await servico.ExcluirAsync(id, RevEsperada.Ler(rev), cancelamento);
            return TypedResults.NoContent();
        });
    }

    private static FormatoPlanilha LerFormato(string? formato) => EnumConsulta.Ler<FormatoPlanilha>(formato) ?? FormatoPlanilha.Xlsx;
}
