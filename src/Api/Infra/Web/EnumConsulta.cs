using Dominio.Comum;

namespace Api.Infra.Web;

public static class EnumConsulta
{
    public static T? Ler<T>(string? texto)
        where T : struct, Enum
    {
        if (string.IsNullOrEmpty(texto))
        {
            return null;
        }

        return char.IsAsciiLetter(texto[0]) && !texto.Contains(',', StringComparison.Ordinal) && Enum.TryParse<T>(texto, true, out var valor)
            ? valor
            : throw ErroAplicacao.Invalido("filtro_invalido", "Filtro inválido");
    }
}
