namespace Dominio.Anexos;

public static class TipoArquivo
{
    public const int BytesNecessarios = 12;

    public static string? Detectar(ReadOnlySpan<byte> inicio) => inicio switch
    {
        _ when inicio.StartsWith("%PDF-"u8) => "application/pdf",
        _ when inicio.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) => "image/png",
        _ when inicio.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) => "image/jpeg",
        _ when inicio.Length >= BytesNecessarios && inicio.StartsWith("RIFF"u8) && inicio[8..].StartsWith("WEBP"u8) => "image/webp",
        _ => null,
    };
}
