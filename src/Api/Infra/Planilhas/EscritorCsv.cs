using System.Globalization;
using System.Text;

namespace Api.Infra.Planilhas;

public static class EscritorCsv
{
    private const string InicioDeFormula = "=+-@\t\r";

    private static readonly CultureInfo Brasil = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly UTF8Encoding ComMarca = new(true);

    public static byte[] Escrever(Tabela tabela)
    {
        var texto = new StringBuilder();
        Acrescentar(texto, tabela.Colunas);
        foreach (var linha in tabela.Linhas)
        {
            Acrescentar(texto, linha);
        }

        return [.. ComMarca.GetPreamble(), .. ComMarca.GetBytes(texto.ToString())];
    }

    private static void Acrescentar(StringBuilder texto, IEnumerable<object?> valores) =>
        texto.AppendJoin(';', valores.Select(Formatar)).Append("\r\n");

    private static string Formatar(object? valor) => valor switch
    {
        null => string.Empty,
        Dinheiro dinheiro => (dinheiro.Centavos / 100m).ToString("0.00", Brasil),
        DateOnly data => data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
        _ => Proteger(valor.ToString() ?? string.Empty),
    };

    private static string Proteger(string texto)
    {
        var seguro = texto.Length > 0 && InicioDeFormula.Contains(texto[0], StringComparison.Ordinal) ? $"'{texto}" : texto;
        return seguro.AsSpan().IndexOfAny(";\"\r\n") < 0 ? seguro : $"\"{seguro.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
