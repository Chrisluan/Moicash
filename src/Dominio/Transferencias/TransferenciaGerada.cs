using Dominio.Comum;

namespace Dominio.Transferencias;

public sealed class TransferenciaGerada : IDoTenant
{
    public Guid TenantId { get; set; }

    public Guid Id { get; set; }

    public Guid RegraId { get; set; }

    public Guid EntradaId { get; set; }

    public Guid LancamentoId { get; set; }

    public DateTime CriadoEm { get; set; }
}
