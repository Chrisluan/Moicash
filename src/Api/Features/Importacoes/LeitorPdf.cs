using System.Globalization;
using System.Text.RegularExpressions;
using Dominio.Comum;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Exceptions;

namespace Api.Features.Importacoes;

public static partial class LeitorPdf
{
    private const int MaximoPaginas = 100;
    private const double ToleranciaDaLinha = 3;

    private static readonly string[] Meses = ["JAN", "FEV", "MAR", "ABR", "MAI", "JUN", "JUL", "AGO", "SET", "OUT", "NOV", "DEZ"];

    public static bool EhPdf(byte[] conteudo) => conteudo.AsSpan().StartsWith("%PDF"u8);

    public static List<LinhaLida> Ler(byte[] conteudo) => Interpretar(Linhas(conteudo));

    public static List<string> Linhas(byte[] conteudo)
    {
        try
        {
            using var documento = PdfDocument.Open(conteudo);
            if (documento.NumberOfPages > MaximoPaginas)
            {
                throw ErroAplicacao.Invalido("arquivo_grande", $"Envie um PDF de até {MaximoPaginas} páginas");
            }

            return documento.GetPages().SelectMany(LinhasDaPagina).ToList();
        }
        catch (PdfDocumentEncryptedException)
        {
            throw ErroAplicacao.Invalido("pdf_com_senha", "Este PDF tem senha. Salve uma cópia sem senha e tente de novo");
        }
        catch (Exception erro) when (erro is not (ErroAplicacao or OutOfMemoryException))
        {
            throw ErroAplicacao.Invalido("arquivo_invalido", "Não consegui ler este PDF. Tente o arquivo em planilha");
        }
    }

    public static List<LinhaLida> Interpretar(IReadOnlyList<string> linhas)
    {
        var ultima = linhas.SelectMany(l => DataCompleta().Matches(l)).Select(m => Valores.Data(m.Value)).Max();
        var lidas = new List<LinhaLida>();
        foreach (var achado in linhas.Select(l => Movimento().Match(l)).Where(m => m.Success))
        {
            var descricao = achado.Groups["descricao"].Value.Trim();
            if (LerData(achado.Groups["data"].Value, ultima) is { } data
                && Valores.Centavos(achado.Groups["valor"].Value) is { } valor and not 0
                && !Valores.Normalizar(descricao).StartsWith("saldo", StringComparison.Ordinal))
            {
                lidas.Add(new LinhaLida(lidas.Count + 1, data, descricao, [new ItemLido(valor)]));
            }
        }

        return lidas;
    }

    private static DateOnly? LerData(string texto, DateOnly? ultima)
    {
        var partes = texto.ToUpperInvariant().Split([' ', '/', '-', '.'], StringSplitOptions.RemoveEmptyEntries);
        var mes = Array.FindIndex(Meses, m => partes[1].StartsWith(m, StringComparison.Ordinal)) + 1;
        var numero = mes > 0 ? mes.ToString(CultureInfo.InvariantCulture) : partes[1];
        if (partes.Length > 2)
        {
            return Valores.Data($"{partes[0]}-{numero}-{partes[2]}");
        }

        if (ultima is not { } limite)
        {
            return null;
        }

        var data = Valores.Data($"{partes[0]}-{numero}-{limite.Year}");
        return data > limite.AddMonths(1) ? data.Value.AddYears(-1) : data;
    }

    private static IEnumerable<string> LinhasDaPagina(Page pagina)
    {
        var linha = new List<Word>();
        foreach (var palavra in pagina.GetWords().OrderByDescending(p => p.BoundingBox.Bottom))
        {
            if (linha.Count > 0 && linha[0].BoundingBox.Bottom - palavra.BoundingBox.Bottom > ToleranciaDaLinha)
            {
                yield return Juntar(linha);
                linha.Clear();
            }

            linha.Add(palavra);
        }

        if (linha.Count > 0)
        {
            yield return Juntar(linha);
        }
    }

    private static string Juntar(List<Word> palavras) => string.Join(' ', palavras.OrderBy(p => p.BoundingBox.Left).Select(p => p.Text));

    [GeneratedRegex(@"\b\d{2}/\d{2}/\d{4}\b", RegexOptions.None, 1000)]
    private static partial Regex DataCompleta();

    [GeneratedRegex(
        @"^(?<data>\d{2}(?:[/.-]\d{2}(?:[/.-](?:\d{4}|\d{2}))?|[ /](?:jan|fev|mar|abr|mai|jun|jul|ago|set|out|nov|dez)[a-z]*\.?(?:[ /]\d{4})?))\s+(?<descricao>.*?\S)\s+(?<valor>[-+\u2212(]?\s?(?:R\$\s?)?[-+\u2212]?\s?(?:\d{1,3}(?:\.\d{3})+|\d+),\d{2}\)?(?:\s?[-+CD](?![\w]))?)(?:\s+[-+\u2212(]?\s?(?:R\$\s?)?[-+\u2212]?\s?[\d.]+,\d{2}\)?(?:\s?[-+CD])?)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        1000)]
    private static partial Regex Movimento();
}
