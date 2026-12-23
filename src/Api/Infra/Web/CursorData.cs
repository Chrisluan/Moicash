using System.Globalization;
using Dominio.Comum;

namespace Api.Infra.Web;

public sealed record CursorData(DateOnly Data, int Ordem, Guid Id)
{
    private const string FormatoData = "yyyyMMdd";

    public static CursorData? Ler(string? texto)
    {
        if (string.IsNullOrEmpty(texto))
        {
            return null;
        }

        var partes = texto.Split('_');
        return partes.Length == 3
            && DateOnly.TryParseExact(partes[0], FormatoData, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data)
            && int.TryParse(partes[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var ordem)
            && Guid.TryParseExact(partes[2], "N", out var id)
                ? new CursorData(data, ordem, id)
                : throw ErroAplicacao.Invalido("cursor_invalido", "Cursor inválido");
    }

    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture, $"{Data.ToString(FormatoData, CultureInfo.InvariantCulture)}_{Ordem}_{Id:N}");
}
