using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Lancamentos;

namespace Dominio.Transferencias;

public enum TipoTransferencia
{
    Percentual,
    Valor,
}

public sealed class TransferenciaProgramada : Cadastro
{
    public const int PercentualMaximo = 10_000;

    public Guid ContaOrigemId { get; set; }

    public Guid ContaDestinoId { get; set; }

    public TipoTransferencia Tipo { get; set; }

    public int? PercentualCentesimos { get; set; }

    public long? ValorCentavos { get; set; }

    public void Definir(Guid origemId, Guid destinoId, TipoTransferencia tipo, int? percentualCentesimos, long? valorCentavos)
    {
        if (origemId == destinoId)
        {
            throw ErroAplicacao.Invalido("destino_igual_origem", "Escolha uma conta de destino diferente da origem");
        }

        var porPercentual = tipo == TipoTransferencia.Percentual;
        if (porPercentual ? percentualCentesimos is null or <= 0 or > PercentualMaximo : percentualCentesimos is not null)
        {
            throw ErroAplicacao.Invalido("percentual_invalido", "Informe um percentual maior que zero e até 100");
        }

        if (porPercentual ? valorCentavos is not null : valorCentavos is null or <= 0 or > ModeloLancamento.ValorMaximo)
        {
            throw ErroAplicacao.Invalido("valor_invalido", "Informe um valor maior que zero");
        }

        (ContaOrigemId, ContaDestinoId, Tipo) = (origemId, destinoId, tipo);
        (PercentualCentesimos, ValorCentavos) = (percentualCentesimos, valorCentavos);
    }

    public long Calcular(long entradaCentavos) => entradaCentavos <= 0
        ? 0
        : ValorCentavos ?? (long)Math.Round((decimal)entradaCentavos * PercentualCentesimos!.Value / PercentualMaximo, MidpointRounding.AwayFromZero);
}
