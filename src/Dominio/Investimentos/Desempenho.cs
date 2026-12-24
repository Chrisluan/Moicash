namespace Dominio.Investimentos;

public sealed record MesCarteira(DateOnly Mes, long ValorCentavos, long AplicadoCentavos, double Retorno, double Acumulado);

public sealed record FluxoInvestimento(DateOnly Data, long Centavos);

public static class Desempenho
{
    private const int MesesNoAno = 12;
    private const int MinimoDeMeses = 3;
    private const double DiasNoAno = 365;
    private const double Precisao = 1e-9;
    private const int MaximoPassos = 200;

    public static List<MesCarteira> PorMes(long valorInicial, IReadOnlyList<(DateOnly Mes, long Valor)> valores, IReadOnlyCollection<FluxoInvestimento> aportes)
    {
        var (anterior, acumulado) = (valorInicial, 1d);
        var meses = new List<MesCarteira>();
        foreach (var (mes, valor) in valores)
        {
            var dias = DateTime.DaysInMonth(mes.Year, mes.Month);
            var doMes = aportes.Where(a => a.Data.Year == mes.Year && a.Data.Month == mes.Month).ToList();
            var aplicado = doMes.Sum(a => a.Centavos);
            var medio = anterior + doMes.Sum(a => (double)a.Centavos * (dias - a.Data.Day + 1) / dias);
            var retorno = medio > 0 ? (valor - anterior - aplicado) / medio : 0;
            acumulado *= 1 + retorno;
            meses.Add(new MesCarteira(mes, valor, aplicado, retorno, acumulado - 1));
            anterior = valor;
        }

        return meses;
    }

    public static double? Volatilidade(IReadOnlyCollection<double> retornos)
    {
        if (retornos.Count < MinimoDeMeses)
        {
            return null;
        }

        var media = retornos.Average();
        return Math.Sqrt(retornos.Sum(r => Math.Pow(r - media, 2)) / (retornos.Count - 1)) * Math.Sqrt(MesesNoAno);
    }

    public static double? Sharpe(IReadOnlyList<double> retornos, IReadOnlyList<double> livreDeRisco)
    {
        if (retornos.Count != livreDeRisco.Count || Volatilidade(retornos) is not { } volatilidade || volatilidade < Precisao)
        {
            return null;
        }

        return retornos.Zip(livreDeRisco, (r, livre) => r - livre).Average() * MesesNoAno / volatilidade;
    }

    public static double? TaxaInterna(IReadOnlyCollection<FluxoInvestimento> fluxos)
    {
        if (!fluxos.Any(f => f.Centavos > 0) || !fluxos.Any(f => f.Centavos < 0))
        {
            return null;
        }

        var inicio = fluxos.Min(f => f.Data).DayNumber;
        var (baixa, alta) = (-0.9999, 1d);
        while (Valor(alta) > 0 && alta < 1e6)
        {
            alta *= 2;
        }

        if (Valor(baixa) < 0 || Valor(alta) > 0)
        {
            return null;
        }

        for (var passo = 0; passo < MaximoPassos && alta - baixa > Precisao; passo++)
        {
            var meio = (baixa + alta) / 2;
            (baixa, alta) = Valor(meio) > 0 ? (meio, alta) : (baixa, meio);
        }

        return (baixa + alta) / 2;

        double Valor(double taxa) => fluxos.Sum(f => f.Centavos / Math.Pow(1 + taxa, (f.Data.DayNumber - inicio) / DiasNoAno));
    }
}
