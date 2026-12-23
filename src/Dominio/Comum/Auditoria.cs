namespace Dominio.Comum;

public enum AcaoAuditoria
{
    Criar,
    Editar,
    Excluir,
}

public sealed class Auditoria : IDoTenant
{
    public Guid TenantId { get; set; }

    public Guid Id { get; set; }

    public Guid? UsuarioId { get; set; }

    public string? Ip { get; set; }

    public required string Entidade { get; set; }

    public Guid EntidadeId { get; set; }

    public AcaoAuditoria Acao { get; set; }

    public string? Antes { get; set; }

    public string? Depois { get; set; }

    public DateTime CriadoEm { get; set; }
}
