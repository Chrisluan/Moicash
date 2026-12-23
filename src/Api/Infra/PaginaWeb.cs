using Microsoft.AspNetCore.StaticFiles;

namespace Api.Infra;

public static class PaginaWeb
{
    private const string SemCache = "no-cache";
    private const string Imutavel = "public, max-age=31536000, immutable";

    private static readonly StaticFileOptions Opcoes = new() { OnPrepareResponse = DefinirCache };

    public static void UsarArquivosWeb(this WebApplication app)
    {
        app.UseDefaultFiles();
        app.UseStaticFiles(Opcoes);
    }

    public static void MapearPaginaWeb(this WebApplication app)
    {
        app.Map("/api/{**resto}", () => TypedResults.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Recurso não encontrado",
            extensions: new Dictionary<string, object?> { ["codigo"] = "rota_inexistente" }))
            .ExcludeFromDescription();
        app.MapFallbackToFile("index.html", Opcoes);
    }

    private static void DefinirCache(StaticFileResponseContext contexto)
    {
        var imutavel = contexto.Context.Request.Path.StartsWithSegments("/assets");
        contexto.Context.Response.Headers.CacheControl = imutavel ? Imutavel : SemCache;
    }
}
