using Dominio.Comum;

namespace Api.Infra.Web;

public static class ProtecaoApi
{
    public const string CabecalhoApp = "X-App";

    public static void UsarProtecaoApi(this WebApplication app)
    {
        app.Use((http, proximo) =>
        {
            var cabecalhos = http.Response.Headers;
            cabecalhos.XContentTypeOptions = "nosniff";
            cabecalhos.XFrameOptions = "DENY";
            cabecalhos["Referrer-Policy"] = "same-origin";
            if (http.Request.Path.StartsWithSegments("/api"))
            {
                cabecalhos.CacheControl = "no-store";
                ExigirCabecalhoApp(http.Request);
            }

            return proximo(http);
        });
    }

    private static void ExigirCabecalhoApp(HttpRequest requisicao)
    {
        var leitura = HttpMethods.IsGet(requisicao.Method) || HttpMethods.IsHead(requisicao.Method);
        if (!leitura && !requisicao.Headers.ContainsKey(CabecalhoApp))
        {
            throw ErroAplicacao.Invalido("cabecalho_app_ausente", $"Envie o cabeçalho {CabecalhoApp}");
        }
    }
}
