using Dominio.Comum;

namespace Dominio.Lancamentos;

public sealed class LancamentoItem : EntidadeTenant
{
    public Guid LancamentoId { get; set; }

    public int Posicao { get; set; }

    public TipoItem Tipo { get; set; }

    public long ValorCentavos { get; set; }

    public Guid? CategoriaId { get; set; }

    public Guid? CentroId { get; set; }

    public Guid? ProjetoId { get; set; }

    public Guid? ContaDestinoId { get; set; }

    public long? ValorDestinoCentavos { get; set; }

    public DateTime? ConciliadoDestinoEm { get; set; }

    public ModeloItem ComoModelo() =>
        new(Tipo, ValorCentavos, CategoriaId, CentroId, ProjetoId, ContaDestinoId, ValorDestinoCentavos);

    public void Aplicar(ModeloItem modelo)
    {
        Tipo = modelo.Tipo;
        ValorCentavos = modelo.ValorCentavos;
        CategoriaId = modelo.CategoriaId;
        CentroId = modelo.CentroId;
        ProjetoId = modelo.ProjetoId;
        ContaDestinoId = modelo.ContaDestinoId;
        ValorDestinoCentavos = modelo.ValorDestinoCentavos;
    }
}
