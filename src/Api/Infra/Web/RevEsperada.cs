using System.Globalization;
using Dominio.Comum;

namespace Api.Infra.Web;

public static class RevEsperada
{
    public static long Ler(string? ifMatch)
    {
        if (string.IsNullOrWhiteSpace(ifMatch))
        {
            throw new ErroAplicacao(TipoErro.RevAusente, "rev_ausente", "Envie o cabeçalho If-Match com a rev");
        }

        return long.TryParse(ifMatch.Trim('"'), NumberStyles.None, CultureInfo.InvariantCulture, out var rev)
            ? rev
            : throw ErroAplicacao.Invalido("rev_invalida", "O cabeçalho If-Match deve conter a rev");
    }

    public static void Conferir(EntidadeTenant entidade, long esperada)
    {
        if (entidade.Rev != esperada)
        {
            throw ErroAplicacao.RevDivergente();
        }
    }
}
