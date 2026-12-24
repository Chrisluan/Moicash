using Dominio.Comum;

namespace Dominio.Cadastros;

public enum TipoContato
{
    Cliente,
    Fornecedor,
    Ambos,
}

public sealed class Contato : Cadastro
{
    public const int TamanhoTelefone = 30;

    public const int TamanhoEmail = 254;

    public const int TamanhoEndereco = 300;

    public TipoContato Tipo { get; set; }

    public string? Documento { get; set; }

    public string? Email { get; set; }

    public string? Telefone { get; set; }

    public string? Endereco { get; set; }

    public static string? Opcional(string? texto, int tamanho)
    {
        var limpo = texto?.Trim();
        if (limpo?.Length > tamanho)
        {
            throw ErroAplicacao.Invalido("texto_longo", $"Use até {tamanho} caracteres");
        }

        return string.IsNullOrEmpty(limpo) ? null : limpo;
    }
}
