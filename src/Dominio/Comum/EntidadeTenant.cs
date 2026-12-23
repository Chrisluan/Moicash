namespace Dominio.Comum;

public abstract class EntidadeTenant : IDoTenant
{
    public Guid TenantId { get; set; }

    public Guid Id { get; set; }

    public long Rev { get; set; }

    public DateTime CriadoEm { get; set; }

    public DateTime AtualizadoEm { get; set; }

    public DateTime? ExcluidoEm { get; set; }

    public Guid? CriadoPor { get; set; }
}
