namespace Dados;

public sealed class ContextoAtual
{
    private Guid? tenantId;

    public Guid TenantId => tenantId ?? throw new InvalidOperationException("Nenhum tenant definido");

    public Guid? UsuarioId { get; private set; }

    public string? Ip { get; private set; }

    public void DefinirTenant(Guid id) => tenantId = id;

    public void DefinirAutor(Guid usuarioId, string? ip)
    {
        UsuarioId = usuarioId;
        Ip = ip;
    }
}
