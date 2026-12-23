using Dominio.Comum;

namespace Dominio.Acesso;

public sealed class Convite : EntidadeTenant
{
    public required string Email { get; set; }

    public Papel Papel { get; set; }

    public Dictionary<Modulo, NivelAcesso> Permissoes { get; set; } = [];

    public Dictionary<Guid, NivelAcesso>? Contas { get; set; }

    [NaoAuditar]
    public required byte[] TokenHash { get; set; }

    public DateTime ExpiraEm { get; set; }

    public DateTime? AceitoEm { get; set; }
}
