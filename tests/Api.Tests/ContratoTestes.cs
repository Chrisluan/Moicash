using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;

namespace Api.Tests;

public sealed class ContratoTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    [Fact]
    public async Task DocumentoOpenApiDoWebEstaAtualizado()
    {
        await using var desenvolvimento = servidor.WithWebHostBuilder(c => c.UseEnvironment("Development"));
        var documento = JsonNode.Parse(await desenvolvimento.CreateClient().GetStringAsync("/openapi/v1.json"))!.AsObject();
        documento.Remove("servers");
        var atual = documento.ToJsonString(new() { WriteIndented = true, NewLine = "\n" }) + "\n";
        var arquivo = CaminhoDocumento();
        if (Environment.GetEnvironmentVariable("ATUALIZAR_OPENAPI") == "1")
        {
            await File.WriteAllTextAsync(arquivo, atual);
        }

        Assert.Equal((await File.ReadAllTextAsync(arquivo)).ReplaceLineEndings("\n"), atual);
    }

    [Fact]
    public void ContratosTemNomesUnicos()
    {
        var repetidos = typeof(Program).Assembly.GetTypes()
            .Where(t => t.Namespace?.StartsWith("Api.Features", StringComparison.Ordinal) == true)
            .Where(t => t.GetMethod("<Clone>$") is not null)
            .GroupBy(t => t.Name)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key);
        Assert.Empty(repetidos);
    }

    private static string CaminhoDocumento([CallerFilePath] string origem = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(origem)!, "..", "..", "web", "openapi.json"));
}
