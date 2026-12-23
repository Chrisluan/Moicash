namespace Dominio.Acesso;

public sealed class Usuario
{
    public Guid Id { get; set; }

    public required string Email { get; set; }

    public required string Nome { get; set; }

    public required string SenhaHash { get; set; }

    public DateTime? EmailConfirmadoEm { get; set; }

    public string? MfaSegredo { get; set; }

    public DateTime? MfaAtivadoEm { get; set; }

    public long MfaUltimoPasso { get; set; }

    public int FalhasLogin { get; set; }

    public DateTime? BloqueadoAte { get; set; }

    public DateTime CriadoEm { get; set; }

    public static string NormalizarEmail(string email) => email.Trim().ToLowerInvariant();
}
