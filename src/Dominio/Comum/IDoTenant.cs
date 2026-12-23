namespace Dominio.Comum;

public interface IDoTenant
{
    Guid TenantId { get; set; }

    Guid Id { get; set; }
}
