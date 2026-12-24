using System.Text;
using Api.Features.Importacoes;
using Api.Infra.Planilhas;
using Dominio.Comum;

namespace Api.Tests;

public sealed class ImportacaoLeituraTestes
{
    [Theory]
    [InlineData("1.234,56", 123_456)]
    [InlineData("-1,234.56", -123_456)]
    [InlineData("R$ 1.234", 123_400)]
    [InlineData("- R$ 0,5", -50)]
    [InlineData("(12,30)", -1_230)]
    [InlineData("12,30 D", -1_230)]
    [InlineData("12,30 C", 1_230)]
    [InlineData("1.234.567", 123_456_700)]
    [InlineData("1234.5", 123_450)]
    public void LeValoresEmFormatosDiferentes(string texto, long centavos) => Assert.Equal(centavos, Valores.Centavos(texto));

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("99999999999999999999")]
    public void RecusaValorQueNaoENumero(string texto) => Assert.Null(Valores.Centavos(texto));

    [Fact]
    public void LeDatasEReconheceMesNaFrente()
    {
        var esperado = new DateOnly(2026, 12, 5);
        foreach (var texto in new[] { "05/12/2026", "5.12.26", "2026-12-05", "20261205", "05/12/2026 10:30", "2026-12-05T10:30:00" })
        {
            Assert.Equal(esperado, Valores.Data(texto));
        }

        Assert.True(Valores.UsaMesPrimeiro(["01/05/2026", "12/25/2026"]));
        Assert.False(Valores.UsaMesPrimeiro(["25/12/2026", "2026-12-25"]));
        Assert.Equal(esperado, Valores.Data("12/05/2026", true));
        Assert.Null(Valores.Data("31/02/2026"));
    }

    [Fact]
    public void LeOfxDeBancoBrasileiro()
    {
        var ofx = "OFXHEADER:100\r\nCHARSET:1252\r\n<OFX><BANKTRANLIST><STMTTRN><TRNTYPE>DEBIT<DTPOSTED>20261205120000[-3:BRT]<TRNAMT>-1234,56<FITID>A1<MEMO>PADARIA S\u00c3O JO\u00c3O &amp; CIA\r\n</STMTTRN>"
            + "<STMTTRN>\r\n<DTPOSTED>20261206\r\n<TRNAMT>150.000\r\n<FITID>A2\r\n<NAME>PIX\r\n<MEMO>Recebido\r\n</STMTTRN></BANKTRANLIST></OFX>";
        var linhas = LeitorArquivo.Ler(Encoding.Latin1.GetBytes(ofx));
        Assert.Equal(["PADARIA S\u00c3O JO\u00c3O & CIA", "PIX - Recebido"], linhas.Select(l => l.Descricao));
        Assert.Equal([-123_456L, 15_000L], linhas.Select(l => l.Itens[0].ValorCentavos!.Value));
        Assert.Equal(new DateOnly(2026, 12, 5), linhas[0].Data);
        Assert.Equal("A2", linhas[1].Fitid);
    }

    [Fact]
    public void LeQifComMesNaFrente()
    {
        var linhas = LeitorArquivo.Ler("!Type:Bank\nD12/25'26\nT-10.50\nPMercado\nLCasa\n^\nD12/05'26\nT20.00\nMDep\u00f3sito\n^\n"u8.ToArray());
        Assert.Equal([new DateOnly(2026, 12, 25), new DateOnly(2026, 12, 5)], linhas.Select(l => l.Data!.Value));
        Assert.Equal(["Mercado", "Dep\u00f3sito"], linhas.Select(l => l.Descricao));
        Assert.Equal("Casa", linhas[0].Itens[0].Categoria);
        Assert.Equal(-1_050, linhas[0].Itens[0].ValorCentavos);
    }

    [Fact]
    public void LeCsvComPreambuloAspasECreditoDebito()
    {
        var linhas = LeitorArquivo.Ler(Encoding.Latin1.GetBytes(
            "Extrato;conta 1\r\n\r\nData;Hist\u00f3rico;Cr\u00e9dito;D\u00e9bito\r\n05/12/2026;\"Loja; \"\"X\"\"\nCentro\";;10,00\r\n06/12/2026;Sal\u00e1rio;1.000,00;\r\n;Total;;\r\n"));
        Assert.Equal(["Loja; \"X\"\nCentro", "Sal\u00e1rio"], linhas.Select(l => l.Descricao));
        Assert.Equal([-1_000L, 100_000L], linhas.Select(l => l.Itens[0].ValorCentavos!.Value));
        Assert.All(linhas, l => Assert.True(l.Realizada));
    }

    [Fact]
    public void LeAPlanilhaQueOSistemaEscreve()
    {
        var tabela = new Tabela(
            "x",
            ["Data", "Descri\u00e7\u00e3o", "Valor"],
            [[new DateOnly(2026, 12, 5), "=soma", new Dinheiro(-1_234)], [null, "Sem data", new Dinheiro(1)]]);
        foreach (var conteudo in new[] { EscritorXlsx.Escrever(tabela), EscritorCsv.Escrever(tabela) })
        {
            var linhas = LeitorArquivo.Ler(conteudo);
            Assert.Equal(["=soma", "Sem data"], linhas.Select(l => l.Descricao));
            Assert.Equal(new DateOnly(2026, 12, 5), linhas[0].Data);
            Assert.Equal(-1_234, linhas[0].Itens[0].ValorCentavos);
            Assert.Null(linhas[1].Data);
        }
    }

    [Fact]
    public void RecusaArquivosQueNaoEntende()
    {
        Assert.Equal("arquivo_invalido", Codigo("%PDF-1.7 x"u8.ToArray()));
        Assert.Equal("arquivo_invalido", Codigo("PK\u0003\u0004quebrado"u8.ToArray()));
        Assert.Equal("colunas_ausentes", Codigo("nome;idade\nAna;3"u8.ToArray()));
        static string Codigo(byte[] conteudo) => Assert.Throws<ErroAplicacao>(() => LeitorArquivo.Ler(conteudo)).Codigo;
    }
}
