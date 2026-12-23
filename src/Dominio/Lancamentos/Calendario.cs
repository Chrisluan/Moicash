namespace Dominio.Lancamentos;

public static class Calendario
{
    public static DateOnly Deslocar(DateOnly ancora, Frequencia frequencia, int passos) => frequencia switch
    {
        Frequencia.Diaria => ancora.AddDays(passos),
        Frequencia.Semanal => ancora.AddDays(7 * passos),
        Frequencia.Quinzenal => ancora.AddDays(15 * passos),
        Frequencia.Mensal => ancora.AddMonths(passos),
        Frequencia.Bimestral => ancora.AddMonths(2 * passos),
        Frequencia.Trimestral => ancora.AddMonths(3 * passos),
        Frequencia.Semestral => ancora.AddMonths(6 * passos),
        Frequencia.Anual => ancora.AddMonths(12 * passos),
        _ => throw new ArgumentOutOfRangeException(nameof(frequencia)),
    };

    public static DateOnly Ajustar(DateOnly data, AjusteFimDeSemana ajuste) => (data.DayOfWeek, ajuste) switch
    {
        (DayOfWeek.Saturday, AjusteFimDeSemana.Antecipar) => data.AddDays(-1),
        (DayOfWeek.Sunday, AjusteFimDeSemana.Antecipar) => data.AddDays(-2),
        (DayOfWeek.Saturday, AjusteFimDeSemana.Adiar) => data.AddDays(2),
        (DayOfWeek.Sunday, AjusteFimDeSemana.Adiar) => data.AddDays(1),
        _ => data,
    };
}
