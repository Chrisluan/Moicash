using System.Text;
using System.Xml;
using Api.Infra.Planilhas;
using Dominio.Comum;
using Dominio.Importacoes;

namespace Api.Features.Importacoes;

public static class LeitorArquivo
{
    public const int TamanhoMaximo = 5 * 1024 * 1024;

    private const int FolgaDeLinhas = 100;

    private static readonly UTF8Encoding Estrito = new(false, true);
    private static readonly Encoding Windows = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    public static async Task<List<LinhaLida>> LerAsync(IFormFile arquivo, CancellationToken cancelamento)
    {
        var linhas = Ler(await ConteudoAsync(arquivo, cancelamento));
        return linhas.Count switch
        {
            0 => throw ErroAplicacao.Invalido("arquivo_vazio", "Não encontrei lançamentos neste arquivo"),
            > Importacao.MaximoLinhas => throw ErroAplicacao.Invalido("importacao_grande", $"Envie até {Importacao.MaximoLinhas} lançamentos por arquivo"),
            _ => linhas,
        };
    }

    public static async Task<byte[]> ConteudoAsync(IFormFile arquivo, CancellationToken cancelamento)
    {
        if (arquivo.Length is 0 or > TamanhoMaximo)
        {
            throw ErroAplicacao.Invalido("tamanho_invalido", $"Envie um arquivo de até {TamanhoMaximo / (1024 * 1024)} MB");
        }

        using var memoria = new MemoryStream();
        await arquivo.CopyToAsync(memoria, cancelamento);
        return memoria.ToArray();
    }

    public static List<List<Celula>> LerCelulas(byte[] conteudo, int maximoLinhas)
    {
        if (conteudo.AsSpan().StartsWith("PK"u8))
        {
            return AbrirPlanilha(conteudo, maximoLinhas);
        }

        var texto = Decodificar(conteudo);
        return LeitorCsv.Ler(texto, texto.Count(c => c == ';') >= texto.Count(c => c == ',') ? ';' : ',').Take(maximoLinhas).ToList();
    }

    public static List<LinhaLida> Ler(byte[] conteudo)
    {
        if (conteudo.AsSpan().StartsWith("PK"u8))
        {
            return LeitorPlanilha.Ler(AbrirPlanilha(conteudo, (Importacao.MaximoLinhas * 2) + FolgaDeLinhas));
        }

        if (LeitorPdf.EhPdf(conteudo))
        {
            return LeitorPdf.Ler(conteudo);
        }

        var texto = Decodificar(conteudo);
        if (texto.Contains('\0', StringComparison.Ordinal))
        {
            throw ErroAplicacao.Invalido("tipo_invalido", "Envie um arquivo OFX, OFC, CSV, XLSX, QIF ou PDF");
        }

        return LeitorExtrato.EhOfx(texto) ? LeitorExtrato.LerOfx(texto)
            : LeitorExtrato.EhQif(texto) ? LeitorExtrato.LerQif(texto)
            : LeitorPlanilha.LerTexto(texto);
    }

    private static List<List<Celula>> AbrirPlanilha(byte[] conteudo, int maximoLinhas)
    {
        try
        {
            return LeitorXlsx.Ler(conteudo, maximoLinhas);
        }
        catch (Exception erro) when (erro is InvalidDataException or XmlException)
        {
            throw ErroAplicacao.Invalido("arquivo_invalido", "Não consegui abrir esta planilha. Salve como XLSX ou CSV e tente de novo");
        }
    }

    private static string Decodificar(byte[] conteudo)
    {
        try
        {
            return Estrito.GetString(conteudo).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            return Windows.GetString(conteudo);
        }
    }
}
