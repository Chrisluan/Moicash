using Api.Features;
using Api.Features.Saude;
using Api.Infra;
using Api.Infra.Email;
using Api.Infra.Seguranca;
using Api.Infra.Web;

var construtor = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});
construtor.Logging.AdicionarLogConsole();
construtor.Services.AdicionarBanco(ConfiguracaoAmbiente.LerConexaoBanco(construtor.Configuration));

if (args.Contains(Migrador.Comando))
{
    await using var migracao = construtor.Build();
    return await Migrador.ExecutarAsync(migracao.Services);
}

construtor.Services.AdicionarInfraWeb(ConfiguracaoAmbiente.LerPastaDados(construtor.Configuration));
construtor.Services.AdicionarSeguranca(construtor.Configuration);
construtor.Services.AdicionarEmail(construtor.Configuration);
construtor.Services.AdicionarFeatures();

await using var app = construtor.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UsarProtecaoApi();
app.UsarArquivosWeb();
app.UseRouting();
app.UseAuthentication();
app.UseMiddleware<MiddlewareSessao>();
app.UseAuthorization();
app.UseRateLimiter();
app.MapearSaude();
app.MapearFeatures();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapearPaginaWeb();

await app.RunAsync();
return 0;
