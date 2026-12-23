namespace Dominio.Acesso;

public enum FinalidadeToken
{
    ConfirmarEmail,
    RecuperarSenha,
}

public sealed class TokenUsuario
{
    public Guid Id { get; set; }

    public Guid UsuarioId { get; set; }

    public FinalidadeToken Finalidade { get; set; }

    public required byte[] TokenHash { get; set; }

    public DateTime ExpiraEm { get; set; }

    public DateTime? UsadoEm { get; set; }
}

public sealed class RefreshToken
{
    public Guid Id { get; set; }

    public Guid SessaoId { get; set; }

    public required byte[] TokenHash { get; set; }

    public DateTime CriadoEm { get; set; }

    public DateTime? UsadoEm { get; set; }
}

public sealed class CodigoRecuperacao
{
    public Guid Id { get; set; }

    public Guid UsuarioId { get; set; }

    public required byte[] CodigoHash { get; set; }

    public DateTime? UsadoEm { get; set; }
}
