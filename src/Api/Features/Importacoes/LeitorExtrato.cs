using System.Net;
using System.Text.RegularExpressions;

namespace Api.Features.Importacoes;

public static partial class LeitorExtrato
{
    public static bool EhOfx(string texto) =>
        texto.Contains("<OFX>", StringComparison.OrdinalIgnoreCase) || texto.Contains("<OFC>", StringComparison.OrdinalIgnoreCase);

    public static bool EhQif(string texto) => texto.TrimStart().StartsWith("!Type:", StringComparison.OrdinalIgnoreCase);

    public static List<LinhaLida> LerOfx(string texto)
    {
        var lidas = new List<LinhaLida>();
        foreach (Match bloco in Transacoes().Matches(texto))
        {
            var campos = Campos().Matches(bloco.Value)
                .GroupBy(c => c.Groups[1].Value.ToUpperInvariant())
                .ToDictionary(g => g.Key, g => WebUtility.HtmlDecode(g.First().Groups[2].Value).Trim());
            var data = campos.GetValueOrDefault("DTPOSTED", string.Empty);
            var nome = campos.GetValueOrDefault("NAME", string.Empty);
            var memo = campos.GetValueOrDefault("MEMO", string.Empty);
            lidas.Add(new LinhaLida(
                lidas.Count + 1,
                Valores.Data(data.Length >= 8 ? data[..8] : data),
                Juntar(nome, memo),
                [new ItemLido(Valores.Centavos(campos.GetValueOrDefault("TRNAMT", string.Empty), true))])
            {
                Fitid = campos.GetValueOrDefault("FITID", string.Empty),
            });
        }

        return lidas;
    }

    public static List<LinhaLida> LerQif(string texto)
    {
        var registros = texto.Split('^')
            .Select(r => r.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Where(l => l[0] != '!')
                .GroupBy(l => l[0])
                .ToDictionary(g => g.Key, g => g.First()[1..].Trim()))
            .Where(r => r.Count > 0)
            .ToList();
        var mesPrimeiro = Valores.UsaMesPrimeiro(registros.Select(r => r.GetValueOrDefault('D', string.Empty)));
        return registros.Select((r, i) => new LinhaLida(
            i + 1,
            Valores.Data(r.GetValueOrDefault('D', string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal), mesPrimeiro),
            Juntar(r.GetValueOrDefault('P', string.Empty), r.GetValueOrDefault('M', string.Empty)),
            [new ItemLido(Valores.Centavos(r.GetValueOrDefault('T', string.Empty)), Categoria: r.GetValueOrDefault('L', string.Empty))])).ToList();
    }

    private static string Juntar(string nome, string memo) =>
        memo.Contains(nome, StringComparison.OrdinalIgnoreCase) ? memo
        : nome.Contains(memo, StringComparison.OrdinalIgnoreCase) ? nome
        : $"{nome} - {memo}";

    [GeneratedRegex(@"<(STMTTRN|GENTRN)>.*?(?=</\1>|<\1>|</BANKTRANLIST>|</OF[XC]>|\z)", RegexOptions.IgnoreCase | RegexOptions.Singleline, 5000)]
    private static partial Regex Transacoes();

    [GeneratedRegex(@"<([A-Z0-9.]+)>([^<\r\n]*)", RegexOptions.IgnoreCase, 5000)]
    private static partial Regex Campos();
}
