using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Api.Infra.Web;
using Dados;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;

namespace Api.Infra;

public static class RegistroInfra
{
    private const long TamanhoMaximoRequisicao = 5 * 1024 * 1024;

    private static readonly TimeSpan LimiteEncerramento = TimeSpan.FromSeconds(10);

    public static void AdicionarLogConsole(this ILoggingBuilder log)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        log.ClearProviders();
        log.AddSimpleConsole(opcoes =>
        {
            opcoes.SingleLine = true;
            opcoes.UseUtcTimestamp = true;
            opcoes.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ ";
        });
        log.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
        log.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
        log.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Critical);
        log.AddFilter("Microsoft.EntityFrameworkCore.Update", LogLevel.Critical);
    }

    public static void AdicionarBanco(this IServiceCollection servicos, string conexao)
    {
        servicos.AddSingleton(TimeProvider.System);
        servicos.AddScoped<ContextoAtual>();
        servicos.AddScoped<InterceptorTenant>();
        servicos.AddDbContext<FinancasContexto>((provedor, opcoes) => opcoes
            .UsarMySqlFinancas(conexao)
            .AddInterceptors(provedor.GetRequiredService<InterceptorTenant>()));
    }

    public static void AdicionarInfraWeb(this IServiceCollection servicos, string pastaDados)
    {
        servicos.AddSingleton(new ArmazemAnexos(pastaDados));
        servicos.AddDataProtection()
            .SetApplicationName("financas")
            .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(pastaDados, "chaves")));
        servicos.Configure<HostOptions>(opcoes => opcoes.ShutdownTimeout = LimiteEncerramento);
        servicos.Configure<ForwardedHeadersOptions>(opcoes =>
            opcoes.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
        servicos.Configure<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>(opcoes =>
            opcoes.Limits.MaxRequestBodySize = TamanhoMaximoRequisicao);
        servicos.ConfigureHttpJsonOptions(opcoes =>
        {
            opcoes.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
            opcoes.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false));
            opcoes.SerializerOptions.RespectRequiredConstructorParameters = true;
        });
        servicos.AddProblemDetails(opcoes => opcoes.CustomizeProblemDetails = contexto =>
            contexto.ProblemDetails.Extensions.TryAdd("codigo", TratadorErros.CodigoPadrao(contexto.ProblemDetails.Status)));
        servicos.AddExceptionHandler<TratadorErros>();
        servicos.Configure<RouteHandlerOptions>(opcoes => opcoes.ThrowOnBadRequest = false);
        servicos.AddValidation();
        servicos.AddOpenApi();
    }
}
