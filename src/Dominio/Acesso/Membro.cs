using Dominio.Comum;

namespace Dominio.Acesso;

public sealed class Membro : EntidadeTenant
{
    public Guid UsuarioId { get; set; }

    public Papel Papel { get; set; }

    public Dictionary<Modulo, NivelAcesso> Permissoes { get; set; } = [];

    public Dictionary<Guid, NivelAcesso>? Contas { get; set; }

    public int PermissaoVersao { get; set; } = 1;

    public NivelAcesso NivelNaConta(Guid contaId) =>
        Contas is null ? NivelAcesso.Escrita : Contas.GetValueOrDefault(contaId, NivelAcesso.Nenhum);
}
