namespace Dominio.Lancamentos;

public static class Calendario
{
    public static DateOnly Deslocar(DateOnly ancora, Frequencia frequencia, int passos) => frequencia switch
    {
        Frequencia.Diaria => ancora.AddDays(passos),
        Frequencia.Semanal => ancora.AddDays(7 * passos),
        Frequencia.Quinzenal => ancora.AddDays(15 * passos),
        _ => ancora.AddMonths(passos * (Meses(frequencia) ?? throw new ArgumentOutOfRangeException(nameof(frequencia)))),
    };

    public static int? Meses(Frequencia frequencia) => frequencia switch
    {
        Frequencia.Mensal => 1,
        Frequencia.Bimestral => 2,
        Frequencia.Trimestral => 3,
        Frequencia.Semestral => 6,
        Frequencia.Anual => 12,
        _ => null,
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
