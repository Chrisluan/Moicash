using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace Api.Infra.Planilhas;

public static class LeitorXlsx
{
    private const long MaximoCaracteres = 60_000_000;
    private const int MaximoColunas = 200;

    public static List<List<Celula>> Ler(byte[] conteudo, int maximoLinhas)
    {
        using var pacote = new ZipArchive(new MemoryStream(conteudo), ZipArchiveMode.Read);
        var textos = LerTextos(pacote);
        var folha = pacote.GetEntry(CaminhoDaPrimeiraFolha(pacote)) ?? throw new InvalidDataException();
        using var xml = Abrir(folha);
        var linhas = new List<List<Celula>>();
        xml.MoveToContent();
        var espaco = xml.NamespaceURI;
        while (linhas.Count < maximoLinhas && xml.ReadToFollowing("row", espaco))
        {
            using var ramo = xml.ReadSubtree();
            linhas.Add(LerLinha(XElement.Load(ramo), textos));
        }

        return linhas;
    }

    private static XmlReader Abrir(ZipArchiveEntry parte) => XmlReader.Create(
        parte.Open(),
        new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = MaximoCaracteres, CloseInput = true });

    private static XElement? Carregar(ZipArchive pacote, string caminho)
    {
        if (pacote.GetEntry(caminho) is not { } parte)
        {
            return null;
        }

        using var xml = Abrir(parte);
        return XElement.Load(xml);
    }

    private static string CaminhoDaPrimeiraFolha(ZipArchive pacote)
    {
        var folha = Carregar(pacote, "xl/workbook.xml")?.Descendants().FirstOrDefault(e => e.Name.LocalName == "sheet");
        var id = folha?.Attributes().FirstOrDefault(a => a.Name.LocalName == "id" && a.Name.NamespaceName.Length > 0)?.Value;
        var destino = Carregar(pacote, "xl/_rels/workbook.xml.rels")?.Elements()
            .FirstOrDefault(e => (string?)e.Attribute("Id") == id)?.Attribute("Target")?.Value ?? "worksheets/sheet1.xml";
        return destino.StartsWith('/') ? destino[1..] : $"xl/{destino}";
    }

    private static List<string> LerTextos(ZipArchive pacote) =>
        Carregar(pacote, "xl/sharedStrings.xml")?.Elements().Where(e => e.Name.LocalName == "si").Select(TextoDe).ToList() ?? [];

    private static string TextoDe(XElement elemento) => string.Concat(
        elemento.Descendants().Where(e => e.Name.LocalName == "t" && e.Parent!.Name.LocalName != "rPh").Select(e => e.Value));

    private static List<Celula> LerLinha(XElement linha, List<string> textos)
    {
        var celulas = new List<Celula>();
        foreach (var elemento in linha.Elements().Where(e => e.Name.LocalName == "c"))
        {
            var coluna = (string?)elemento.Attribute("r") is { } referencia ? ColunaDe(referencia) : celulas.Count;
            if (coluna >= MaximoColunas)
            {
                break;
            }

            while (celulas.Count < coluna)
            {
                celulas.Add(new Celula(string.Empty));
            }

            celulas.Add(LerCelula(elemento, textos));
        }

        return celulas;
    }

    private static int ColunaDe(string referencia)
    {
        var coluna = 0;
        foreach (var letra in referencia.TakeWhile(char.IsAsciiLetterUpper))
        {
            coluna = Math.Min((coluna * 26) + letra - 'A' + 1, MaximoColunas + 1);
        }

        return coluna - 1;
    }

    private static Celula LerCelula(XElement celula, List<string> textos)
    {
        var valor = celula.Elements().FirstOrDefault(e => e.Name.LocalName == "v")?.Value ?? string.Empty;
        switch ((string?)celula.Attribute("t"))
        {
            case "s":
                return new Celula(int.TryParse(valor, CultureInfo.InvariantCulture, out var indice) && indice >= 0 && indice < textos.Count
                    ? textos[indice]
                    : string.Empty);
            case "inlineStr":
                return new Celula(TextoDe(celula));
            case null or "n":
                return new Celula(
                    valor, decimal.TryParse(valor, NumberStyles.Float, CultureInfo.InvariantCulture, out var numero) ? numero : null);
            default:
                return new Celula(valor);
        }
    }
}
