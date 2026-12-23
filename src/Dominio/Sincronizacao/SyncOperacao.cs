using Dominio.Comum;

namespace Dominio.Sincronizacao;

public sealed class SyncOperacao : IDoTenant
{
    public Guid TenantId { get; set; }

    public Guid Id { get; set; }

    public required string Resultado { get; set; }

    public DateTime CriadoEm { get; set; }
}
