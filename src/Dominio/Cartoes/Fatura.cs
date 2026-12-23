using Dominio.Comum;

namespace Dominio.Cartoes;

public enum EstadoFatura
{
    Aberta,
    Fechada,
}

public sealed class Fatura : EntidadeTenant
{
    public Guid ContaId { get; set; }

    public DateOnly Competencia { get; set; }

    public DateOnly Fechamento { get; set; }

    public DateOnly Vencimento { get; set; }

    public EstadoFatura Estado { get; set; }

    public long? TotalCentavos { get; set; }

    public void Datar(Cartao cartao)
    {
        Fechamento = cartao.Fechamento(Competencia);
        Vencimento = cartao.Vencimento(Competencia);
    }
}
