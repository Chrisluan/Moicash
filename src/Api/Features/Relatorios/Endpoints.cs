using Api.Features.Lancamentos;
using Api.Infra.Planilhas;
using Api.Infra.Web;
using Dominio.Cadastros;
using Dominio.Comum;

namespace Api.Features.Relatorios;

public static class Endpoints
{
    public static void MapearRelatorios(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/relatorios").WithTags("Relatorios");
        grupo.MapGet("/resumo", async (
            [AsParameters] ConsultaRelatorio consulta,
            ServicoRelatorios servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ResumirAsync(consulta, cancelamento)));
        grupo.MapGet("/itens", async (
            [AsParameters] ConsultaRelatorio consulta,
            [AsParameters] ConsultaItens pagina,
            ServicoRelatorios servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ListarItensAsync(consulta, pagina, cancelamento)));
        grupo.MapGet("/fluxo", async (
            DateOnly de,
            DateOnly ate,
            string? moeda,
            ServicoFluxo servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.CalcularAsync(de, ate, moeda ?? Conta.MoedaPadrao, cancelamento)));
        grupo.MapGet("/fluxo-diario", async (
            DateOnly de,
            DateOnly ate,
            string? moeda,
            Guid[]? contas,
            ServicoFluxo servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.CalcularPorDiaAsync(de, ate, moeda ?? Conta.MoedaPadrao, contas, cancelamento)));
        grupo.MapGet("/posso-comprar", async (
            [AsParameters] ConsultaSimulacao consulta,
            ServicoSimulacao servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.SimularAsync(consulta, cancelamento)));
        grupo.MapGet("/disponivel", async (
            string? moeda,
            ServicoSimulacao servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.DisponivelAsync(moeda ?? Conta.MoedaPadrao, cancelamento)));
        grupo.MapGet("/balanco", async (
            DateOnly data,
            string? moeda,
            ServicoRelatorios servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.BalancoAsync(data, moeda ?? Conta.MoedaPadrao, cancelamento)));
        grupo.MapGet("/pendencias", async (
            [AsParameters] ConsultaPendencias consulta,
            ServicoPendencias servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ListarAsync(consulta, cancelamento)));
        grupo.MapGet("/exportar/{relatorio}", async (
            string relatorio,
            string? formato,
            [AsParameters] ConsultaRelatorio consulta,
            ServicoExportacao servico,
            CancellationToken cancelamento) =>
        {
            var nome = EnumConsulta.Ler<NomeRelatorio>(relatorio) ?? throw ErroAplicacao.NaoEncontrado();
            return (await servico.ExportarAsync(nome, consulta, cancelamento)).ComoArquivo(LerFormato(formato));
        });
        rotas.MapGet("/lancamentos/exportar", async (
            string? formato,
            [AsParameters] ConsultaLancamentos consulta,
            ServicoExportacao servico,
            CancellationToken cancelamento) =>
            (await servico.LancamentosAsync(consulta, cancelamento)).ComoArquivo(LerFormato(formato))).WithTags("Relatorios");
    }

    private static FormatoPlanilha LerFormato(string? formato) => EnumConsulta.Ler<FormatoPlanilha>(formato) ?? FormatoPlanilha.Xlsx;
}
