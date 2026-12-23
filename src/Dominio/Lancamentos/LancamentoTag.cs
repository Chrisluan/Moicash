using Dominio.Comum;

namespace Dominio.Lancamentos;

public sealed class LancamentoTag : IDoTenant
{
    public Guid TenantId { get; set; }

    public Guid Id { get; set; }

    public Guid LancamentoId { get; set; }

    public Guid TagId { get; set; }
}
