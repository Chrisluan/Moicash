using System.Globalization;
using System.Text;
using Api.Infra.Planilhas;
using Dominio.Lancamentos;

namespace Api.Features.Importacoes;

public static class Valores
{
    private static readonly DateOnly DiaZero = new(1899, 12, 30);
    private static readonly string[] AnoPrimeiro = ["yyyy-M-d", "yyyyMMdd"];
    private static readonly string[] DiaPrimeiro = ["d-M-yyyy", "d-M-yy"];
    private static readonly string[] MesPrimeiro = ["M-d-yyyy", "M-d-yy"];

    public static string Normalizar(string texto)
    {
        var limpo = new StringBuilder();
        foreach (var letra in texto.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(letra))
            {
                limpo.Append(char.ToLowerInvariant(letra));
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(letra) != UnicodeCategory.NonSpacingMark && limpo.Length > 0 && limpo[^1] != ' ')
            {
                limpo.Append(' ');
            }
        }

        return limpo.ToString().TrimEnd();
    }

    public static bool UsaMesPrimeiro(IEnumerable<string> datas) => datas.Any(d =>
        Partes(d).Split('-') is [{ Length: <= 2 }, { Length: <= 2 } segunda, _]
        && int.TryParse(segunda, NumberStyles.None, CultureInfo.InvariantCulture, out var dia)
        && dia > 12);

    public static DateOnly? Data(Celula celula, bool mesPrimeiro) =>
        celula.Numero is > 0 and < 200_000
            ? DiaZero.AddDays((int)celula.Numero.Value)
            : Data(celula.Texto, mesPrimeiro);

    public static DateOnly? Data(string texto, bool mesPrimeiro = false) =>
        DateOnly.TryParseExact(
            Partes(texto),
            [.. AnoPrimeiro, .. mesPrimeiro ? MesPrimeiro : DiaPrimeiro],
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var data)
            ? data
            : null;

    public static long? Centavos(Celula celula) =>
        celula.Numero is { } numero ? EmCentavos(numero) : Centavos(celula.Texto);

    public static long? Centavos(string texto, bool pontoSempreDecimal = false)
    {
        var limpo = texto.ToUpperInvariant().Replace("R$", string.Empty, StringComparison.Ordinal).Replace("BRL", string.Empty, StringComparison.Ordinal);
        var negativo = limpo.Contains('-', StringComparison.Ordinal) || limpo.Contains('(', StringComparison.Ordinal) || limpo.TrimEnd().EndsWith('D');
        limpo = new string(limpo.Where(c => !char.IsWhiteSpace(c) && !"+-()CD\u2212".Contains(c, StringComparison.Ordinal)).ToArray());
        if (limpo.Length == 0 || limpo.Any(c => !char.IsAsciiDigit(c) && c is not ('.' or ',')))
        {
            return null;
        }

        var separador = limpo.LastIndexOfAny(['.', ',']);
        var decimais = limpo.Length - separador - 1;
        var ambos = limpo.Contains('.', StringComparison.Ordinal) && limpo.Contains(',', StringComparison.Ordinal);
        var repetido = separador >= 0 && !ambos && limpo.IndexOf(limpo[separador], StringComparison.Ordinal) != separador;
        var temDecimais = separador >= 0 && !repetido && (decimais != 3 || ambos || pontoSempreDecimal);
        var inteiro = temDecimais ? limpo[..separador] : limpo;
        var numero = string.Concat(inteiro.Where(char.IsAsciiDigit)) + (temDecimais ? $".{limpo[(separador + 1)..]}" : string.Empty);
        return decimal.TryParse(numero, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor)
            ? EmCentavos(negativo ? -valor : valor)
            : null;
    }

    private static long? EmCentavos(decimal valor) =>
        Math.Abs(valor) <= ModeloLancamento.ValorMaximo / 100
            ? (long)Math.Round(valor * 100, MidpointRounding.AwayFromZero)
            : null;

    private static string Partes(string data) =>
        data.Trim().Split(' ', 'T')[0].Replace('/', '-').Replace('.', '-').Replace('\'', '-');
}
