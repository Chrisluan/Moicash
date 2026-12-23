using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace Api.Infra.Planilhas;

public static class EscritorXlsx
{
    private const string Planilhas = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relacoes = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Pacote = "http://schemas.openxmlformats.org/package/2006";
    private const string Tipo = "application/vnd.openxmlformats-officedocument.spreadsheetml";
    private const string EstiloData = "1";
    private const string EstiloDinheiro = "2";
    private const string EstiloTitulo = "3";

    private static readonly DateOnly DiaZero = new(1899, 12, 30);

    private static readonly Dictionary<string, string> Partes = new()
    {
        ["[Content_Types].xml"] =
            $"""<Types xmlns="{Pacote}/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="{Tipo}.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="{Tipo}.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="{Tipo}.styles+xml"/></Types>""",
        ["_rels/.rels"] =
            $"""<Relationships xmlns="{Pacote}/relationships"><Relationship Id="r1" Type="{Relacoes}/officeDocument" Target="xl/workbook.xml"/></Relationships>""",
        ["xl/workbook.xml"] =
            $"""<workbook xmlns="{Planilhas}" xmlns:r="{Relacoes}"><sheets><sheet name="Dados" sheetId="1" r:id="r1"/></sheets></workbook>""",
        ["xl/_rels/workbook.xml.rels"] =
            $"""<Relationships xmlns="{Pacote}/relationships"><Relationship Id="r1" Type="{Relacoes}/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="r2" Type="{Relacoes}/styles" Target="styles.xml"/></Relationships>""",
        ["xl/styles.xml"] =
            $"""<styleSheet xmlns="{Planilhas}"><fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border/></borders><cellStyleXfs count="1"><xf/></cellStyleXfs><cellXfs count="4"><xf xfId="0"/><xf numFmtId="14" xfId="0" applyNumberFormat="1"/><xf numFmtId="4" xfId="0" applyNumberFormat="1"/><xf fontId="1" xfId="0" applyFont="1"/></cellXfs><cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles></styleSheet>""",
    };

    public static byte[] Escrever(Tabela tabela)
    {
        using var memoria = new MemoryStream();
        using (var pacote = new ZipArchive(memoria, ZipArchiveMode.Create, true))
        {
            foreach (var (nome, conteudo) in Partes)
            {
                using var parte = new StreamWriter(pacote.CreateEntry(nome).Open(), new UTF8Encoding(false));
                parte.Write($"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?>{conteudo}""");
            }

            using var folha = pacote.CreateEntry("xl/worksheets/sheet1.xml", CompressionLevel.Fastest).Open();
            using var xml = XmlWriter.Create(folha, new XmlWriterSettings { Encoding = new UTF8Encoding(false), CheckCharacters = false });
            EscreverFolha(xml, tabela);
        }

        return memoria.ToArray();
    }

    private static void EscreverFolha(XmlWriter xml, Tabela tabela)
    {
        xml.WriteStartDocument(true);
        xml.WriteStartElement("worksheet", Planilhas);
        xml.WriteStartElement("sheetData");
        EscreverLinha(xml, tabela.Colunas, EstiloTitulo);
        foreach (var linha in tabela.Linhas)
        {
            EscreverLinha(xml, linha, null);
        }

        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void EscreverLinha(XmlWriter xml, IEnumerable<object?> valores, string? estilo)
    {
        xml.WriteStartElement("row");
        foreach (var valor in valores)
        {
            xml.WriteStartElement("c");
            EscreverCelula(xml, valor, estilo);
            xml.WriteEndElement();
        }

        xml.WriteEndElement();
    }

    private static void EscreverCelula(XmlWriter xml, object? valor, string? estilo)
    {
        switch (valor)
        {
            case null:
                return;
            case Dinheiro dinheiro:
                EscreverNumero(xml, EstiloDinheiro, (dinheiro.Centavos / 100m).ToString("0.00", CultureInfo.InvariantCulture));
                return;
            case DateOnly data:
                EscreverNumero(xml, EstiloData, (data.DayNumber - DiaZero.DayNumber).ToString(CultureInfo.InvariantCulture));
                return;
            default:
                EscreverTexto(xml, valor.ToString() ?? string.Empty, estilo);
                return;
        }
    }

    private static void EscreverNumero(XmlWriter xml, string estilo, string numero)
    {
        xml.WriteAttributeString("s", estilo);
        xml.WriteElementString("v", numero);
    }

    private static void EscreverTexto(XmlWriter xml, string texto, string? estilo)
    {
        if (estilo is not null)
        {
            xml.WriteAttributeString("s", estilo);
        }

        xml.WriteAttributeString("t", "inlineStr");
        xml.WriteStartElement("is");
        xml.WriteStartElement("t");
        xml.WriteAttributeString("xml", "space", null, "preserve");
        xml.WriteString(new string(texto.Where(XmlConvert.IsXmlChar).ToArray()));
        xml.WriteEndElement();
        xml.WriteEndElement();
    }
}
