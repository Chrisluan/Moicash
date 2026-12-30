using Api.Infra.Seguranca;

namespace Api.Features.Ia;

public static class Endpoints
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(60);

    public static void AdicionarIa(this IServiceCollection servicos)
    {
        servicos.AddScoped<ServicoDicas>();
        servicos.AddHttpClient<ClienteIa>((provedor, http) =>
        {
            var url = provedor.GetRequiredService<IConfiguration>()["IA_URL"];
            http.BaseAddress = new Uri(
                (string.IsNullOrWhiteSpace(url) ? "https://generativelanguage.googleapis.com/v1beta" : url.TrimEnd('/')) + "/");
            http.Timeout = Limite;
        });
    }

    public static void MapearIa(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/ia").WithTags("Ia");
        grupo.MapGet("/", async (ServicoDicas servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.SituacaoAsync(cancelamento)));
        grupo.MapPut("/chave", async (DadosChaveIa dados, ServicoDicas servico, CancellationToken cancelamento) =>
        {
            await servico.GuardarChaveAsync(dados, cancelamento);
            return TypedResults.NoContent();
        });
        grupo.MapDelete("/chave", async (ServicoDicas servico, CancellationToken cancelamento) =>
        {
            await servico.RemoverChaveAsync(cancelamento);
            return TypedResults.NoContent();
        });
        grupo.MapPost("/dicas", async (ServicoDicas servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.GerarAsync(cancelamento)))
            .RequireRateLimiting(RegistroSeguranca.LimiteAutenticacao);
    }
}
