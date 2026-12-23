using System.Text.Json;

namespace Api.Tests;

public static class Lancar
{
    public static DateOnly Hoje => DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")).DateTime);

    public static object Item(long valorCentavos, Guid? categoriaId = null) =>
        new { tipo = valorCentavos > 0 ? "receita" : "despesa", valorCentavos, categoriaId };

    public static object Para(Guid contaDestinoId, long valorCentavos, long? valorDestinoCentavos = null) =>
        new { tipo = "transferencia", valorCentavos, contaDestinoId, valorDestinoCentavos };

    public static object Dados(
        Guid contaId,
        object item,
        DateOnly? prevista = null,
        DateOnly? efetiva = null,
        object? recorrencia = null,
        string descricao = "Teste",
        string escopo = "este") =>
        new
        {
            contaId,
            descricao,
            dataPrevista = prevista ?? Hoje,
            dataEfetiva = efetiva,
            itens = new[] { item },
            recorrencia,
            escopo,
        };

    public static async Task<List<JsonElement>> TodosAsync(this Cliente cliente, string filtro = "")
    {
        var todos = new List<JsonElement>();
        string? cursor = null;
        do
        {
            var pagina = await cliente.LerAsync($"/api/lancamentos?limite=200&cursor={cursor}&{filtro}");
            todos.AddRange(pagina.GetProperty("itens").EnumerateArray());
            cursor = pagina.GetProperty("proximo").GetString();
        }
        while (cursor is not null);
        return todos;
    }

    public static async Task<(long Confirmado, long Projetado)> SaldoAsync(this Cliente cliente, Guid contaId, DateOnly? ate = null)
    {
        var saldos = await cliente.LerAsync($"/api/contas/saldos{(ate is { } data ? $"?ate={data:yyyy-MM-dd}" : string.Empty)}");
        var saldo = saldos.GetProperty("contas").EnumerateArray().Single(s => s.GetProperty("contaId").GetGuid() == contaId);
        return (saldo.GetProperty("confirmadoCentavos").GetInt64(), saldo.GetProperty("projetadoCentavos").GetInt64());
    }

    public static DateOnly Data(this JsonElement registro, string campo = "dataPrevista") =>
        DateOnly.Parse(registro.GetProperty(campo).GetString()!, System.Globalization.CultureInfo.InvariantCulture);

    public static long Valor(this JsonElement registro) => registro.GetProperty("valorCentavos").GetInt64();

    public static string Texto(this JsonElement registro, string campo) => registro.GetProperty(campo).GetString()!;
}
