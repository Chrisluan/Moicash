using Dominio.Comum;

namespace Dominio.Cadastros;

public abstract class Cadastro : EntidadeTenant
{
    public const int TamanhoNomePadrao = 120;

    public string Nome { get; set; } = string.Empty;

    public bool Arquivada { get; set; }

    public static string ValidarNome(string? nome, int tamanho = TamanhoNomePadrao)
    {
        var limpo = nome?.Trim() ?? string.Empty;
        return limpo.Length > 0 && limpo.Length <= tamanho
            ? limpo
            : throw ErroAplicacao.Invalido("nome_invalido", $"Informe um nome com até {tamanho} caracteres");
    }
}
