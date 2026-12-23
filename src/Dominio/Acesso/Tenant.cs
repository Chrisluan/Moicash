namespace Dominio.Acesso;

public enum TipoTenant
{
    Pessoal,
    Empresarial,
}

public sealed class Tenant
{
    public const string FusoPadrao = "America/Sao_Paulo";

    public Guid Id { get; set; }

    public required string Nome { get; set; }

    public TipoTenant Tipo { get; set; }

    public string Fuso { get; set; } = FusoPadrao;

    public long Rev { get; set; }

    public DateTime CriadoEm { get; set; }
}
