using Dominio.Comum;

namespace Dominio.Anexos;

public sealed class Anexo : EntidadeTenant
{
    public const int TamanhoNome = 200;
    public const int MaximoPorLancamento = 10;
    public const long TamanhoMaximo = 10 * 1024 * 1024;

    public Guid LancamentoId { get; set; }

    public string Nome { get; set; } = string.Empty;

    public string TipoConteudo { get; set; } = string.Empty;

    public long TamanhoBytes { get; set; }

    public static string LimparNome(string? nome)
    {
        var final = (nome ?? string.Empty).Split('/', '\\')[^1];
        var limpo = new string(final.Where(c => !char.IsControl(c) && !"<>:\"|?*".Contains(c, StringComparison.Ordinal)).ToArray()).Trim();
        if (limpo.Length == 0)
        {
            return "anexo";
        }

        var extensao = Path.GetExtension(limpo);
        return limpo.Length <= TamanhoNome || extensao.Length > 10
            ? limpo[..Math.Min(limpo.Length, TamanhoNome)]
            : limpo[..(TamanhoNome - extensao.Length)] + extensao;
    }
}
