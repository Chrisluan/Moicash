namespace Dominio.Acesso;

public enum TipoSessao
{
    Web,
    Mobile,
}

public sealed class Sessao
{
    public Guid Id { get; set; }

    public Guid UsuarioId { get; set; }

    public Guid? TenantId { get; set; }

    public TipoSessao Tipo { get; set; }

    public string? Ip { get; set; }

    public string? Agente { get; set; }

    public DateTime CriadoEm { get; set; }

    public DateTime UltimoUsoEm { get; set; }

    public DateTime ExpiraEm { get; set; }

    public DateTime? RevogadaEm { get; set; }
}
