namespace Dominio.Lancamentos;

public enum Veredito
{
    Pode,
    Atencao,
    NaoPode,
}

public sealed record ParcelaSimulada(DateOnly Data, long ValorCentavos);

public sealed record AvaliacaoCompra(
    Veredito Veredito,
    long MenorSaldoSemCentavos,
    long MenorSaldoComCentavos,
    DateOnly DataMenorSaldo,
    long MaximoCentavos,
    DateOnly Ate);

public static class SimulacaoCompra
{
    public const int MaximoParcelas = 48;
    public const int MesesObservadosNoMinimo = 12;
    private const int MesesDepoisDaUltima = 3;

    public static List<ParcelaSimulada> Parcelar(long totalCentavos, int parcelas, Func<int, DateOnly> data)
    {
        var (valor, resto) = Math.DivRem(totalCentavos, parcelas);
        return Enumerable.Range(0, parcelas)
            .Select(i => new ParcelaSimulada(data(i), valor + (i < resto ? 1 : 0)))
            .ToList();
    }

    /// <summary>Compara o saldo previsto de cada dia, a partir de hoje, com e sem a compra.</summary>
    public static AvaliacaoCompra Avaliar(
        IReadOnlyList<long> saldos,
        DateOnly hoje,
        IReadOnlyList<ParcelaSimulada> parcelas,
        long minimoCentavos)
    {
        var total = parcelas.Sum(p => p.ValorCentavos);
        var primeira = parcelas[0].Data;
        var fim = Maior(parcelas[^1].Data.AddMonths(MesesDepoisDaUltima), hoje.AddMonths(MesesObservadosNoMinimo));
        var ultimoDia = Math.Min(saldos.Count - 1, fim.DayNumber - hoje.DayNumber);
        var (menorSem, menorCom, dataMenor, maximo) = (long.MaxValue, long.MaxValue, primeira, decimal.MaxValue);
        var (pago, proxima) = (0L, 0);
        for (var i = 0; i <= ultimoDia; i++)
        {
            var dia = hoje.AddDays(i);
            while (proxima < parcelas.Count && parcelas[proxima].Data <= dia)
            {
                pago += parcelas[proxima++].ValorCentavos;
            }

            if (dia < primeira)
            {
                continue;
            }

            menorSem = Math.Min(menorSem, saldos[i]);
            if (saldos[i] - pago < menorCom)
            {
                (menorCom, dataMenor) = (saldos[i] - pago, dia);
            }

            maximo = Math.Min(maximo, (decimal)(saldos[i] - minimoCentavos) * total / pago);
        }

        var veredito = menorCom < 0 ? Veredito.NaoPode : menorCom < minimoCentavos ? Veredito.Atencao : Veredito.Pode;
        return new AvaliacaoCompra(
            veredito, menorSem, menorCom, dataMenor, (long)Math.Max(0, Math.Floor(maximo)), hoje.AddDays(ultimoDia));
    }

    private static DateOnly Maior(DateOnly a, DateOnly b) => a > b ? a : b;
}
