using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Infra.Seguranca;

public static class RegistroSeguranca
{
    public const string LimiteAutenticacao = "autenticacao";

    private const string EsquemaPadrao = "financas";
    private const int TentativasPorMinuto = 20;
    private const int IteracoesSenha = 210_000;

    public static void AdicionarSeguranca(this IServiceCollection servicos, IConfiguration configuracao)
    {
        servicos.AddAuthentication(EsquemaPadrao)
            .AddPolicyScheme(EsquemaPadrao, null, opcoes => opcoes.ForwardDefaultSelector = EscolherEsquema)
            .AddCookie(ConfigurarCookie)
            .AddBearerToken();
        servicos.AddAuthorization();
        servicos.AddHttpContextAccessor();
        servicos.Configure<PasswordHasherOptions>(opcoes => opcoes.IterationCount = IteracoesSenha);
        servicos.AddSingleton<IPasswordHasher<ServicoSenha>, PasswordHasher<ServicoSenha>>();
        servicos.AddSingleton<ServicoSenha>();
        servicos.AddScoped<SessaoAtual>();
        servicos.AddScoped<ConsultasGlobais>();
        servicos.AddScoped<ServicoSessao>();
        servicos.AddRateLimiter(opcoes => ConfigurarLimite(opcoes, configuracao));
    }

    private static string EscolherEsquema(HttpContext http) =>
        http.Request.Headers.Authorization.Count > 0
            ? BearerTokenDefaults.AuthenticationScheme
            : CookieAuthenticationDefaults.AuthenticationScheme;

    private static void ConfigurarCookie(CookieAuthenticationOptions opcoes)
    {
        opcoes.Cookie.Name = "__Host-financas";
        opcoes.Cookie.HttpOnly = true;
        opcoes.Cookie.SameSite = SameSiteMode.Lax;
        opcoes.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        opcoes.ExpireTimeSpan = ServicoSessao.Validade;
        opcoes.SlidingExpiration = true;
        opcoes.Events.OnRedirectToLogin = contexto => Responder(contexto.HttpContext, StatusCodes.Status401Unauthorized);
        opcoes.Events.OnRedirectToAccessDenied = contexto => Responder(contexto.HttpContext, StatusCodes.Status403Forbidden);
    }

    private static Task Responder(HttpContext http, int status)
    {
        http.Response.StatusCode = status;
        return Task.CompletedTask;
    }

    private static void ConfigurarLimite(RateLimiterOptions opcoes, IConfiguration configuracao)
    {
        var limite = int.TryParse(configuracao["LIMITE_AUTENTICACAO"], CultureInfo.InvariantCulture, out var valor)
            ? valor
            : TentativasPorMinuto;
        opcoes.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        opcoes.AddPolicy(LimiteAutenticacao, http => RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
            _ => new FixedWindowRateLimiterOptions { PermitLimit = limite, Window = TimeSpan.FromMinutes(1) }));
    }
}
