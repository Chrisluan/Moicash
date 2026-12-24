namespace Dominio.Planos;

public sealed class Plano
{
    public Guid Id { get; set; }

    public required string Nome { get; set; }

    public long PrecoCentavos { get; set; }

    public int LancamentosMes { get; set; }

    public int AnexosMb { get; set; }

    public int UsuariosExtras { get; set; }

    public int MoedasExtras { get; set; }

    public int Ordem { get; set; }

    public bool Padrao { get; set; }
}

public sealed class Assinatura
{
    public Guid TenantId { get; set; }

    public Guid PlanoId { get; set; }

    public DateOnly? VenceEm { get; set; }

    public DateTime AtualizadoEm { get; set; }

    public bool Vencida(DateOnly hoje) => VenceEm < hoje;
}
