using Dominio.Cadastros;
using Dominio.Comum;

namespace Dominio.Recibos;

public sealed class Recibo : EntidadeTenant
{
    public const int TamanhoNome = 120;
    public const int TamanhoReferente = 300;

    public Guid LancamentoId { get; set; }

    public int Numero { get; set; }

    public DateOnly Data { get; set; }

    public long ValorCentavos { get; set; }

    public string Pagador { get; set; } = string.Empty;

    public string? PagadorDocumento { get; set; }

    public string Recebedor { get; set; } = string.Empty;

    public string? RecebedorDocumento { get; set; }

    public string Referente { get; set; } = string.Empty;

    public void Definir(string pagador, string? pagadorDocumento, string recebedor, string? recebedorDocumento, string referente)
    {
        Pagador = Exigir(pagador, TamanhoNome, "Informe quem pagou");
        PagadorDocumento = Documento.Normalizar(pagadorDocumento);
        Recebedor = Exigir(recebedor, TamanhoNome, "Informe quem recebeu");
        RecebedorDocumento = Documento.Normalizar(recebedorDocumento);
        Referente = Exigir(referente, TamanhoReferente, "Informe a que se refere o pagamento");
    }

    private static string Exigir(string? texto, int tamanho, string mensagem)
    {
        var limpo = texto?.Trim() ?? string.Empty;
        return limpo.Length is > 0 && limpo.Length <= tamanho ? limpo : throw ErroAplicacao.Invalido("recibo_invalido", mensagem);
    }
}
