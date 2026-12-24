namespace Dominio.Fiscal;

public enum ClasseCarneLeao
{
    Rendimento,
    LivroCaixa,
    Previdencia,
    Pensao,
}

public sealed record MovimentoCarneLeao(
    DateOnly Mes,
    long RendimentosCentavos,
    long LivroCaixaCentavos,
    long PrevidenciaCentavos,
    long PensaoCentavos);

public sealed record MesCarneLeao(
    DateOnly Mes,
    long RendimentosCentavos,
    long LivroCaixaCentavos,
    long LivroCaixaUsadoCentavos,
    long PrevidenciaCentavos,
    long PensaoCentavos,
    long DependentesCentavos,
    long DeducoesCentavos,
    bool Simplificado,
    long BaseCentavos,
    long? ImpostoCentavos,
    long LivroCaixaASomarCentavos);

public static class CarneLeao
{
    public const string CodigoReceita = "0190";

    public static List<MesCarneLeao> Apurar(int ano, int dependentes, IReadOnlyCollection<MovimentoCarneLeao> movimentos)
    {
        var porMes = movimentos.ToDictionary(m => m.Mes);
        var excesso = 0L;
        return Enumerable.Range(1, 12).Select(numero =>
        {
            var mes = new DateOnly(ano, numero, 1);
            var apurado = ApurarMes(porMes.GetValueOrDefault(mes) ?? new(mes, 0, 0, 0, 0), dependentes, excesso);
            excesso = apurado.LivroCaixaASomarCentavos;
            return apurado;
        }).ToList();
    }

    private static MesCarneLeao ApurarMes(MovimentoCarneLeao movimento, int dependentes, long excesso)
    {
        var rendimentos = Math.Max(0, movimento.RendimentosCentavos);
        var disponivel = Math.Max(0, movimento.LivroCaixaCentavos + excesso);
        var livroCaixa = Math.Min(disponivel, rendimentos);
        var tabela = TabelaMensal.Em(movimento.Mes);
        var porDependentes = rendimentos == 0 ? 0 : EmCentavos((tabela?.PorDependente ?? 0m) * dependentes);
        var detalhadas = livroCaixa + movimento.PrevidenciaCentavos + movimento.PensaoCentavos + porDependentes;
        var simplificado = rendimentos == 0 ? 0 : EmCentavos(tabela?.DescontoSimplificado ?? 0m);
        var deducoes = Math.Min(rendimentos, Math.Max(detalhadas, simplificado));
        return new MesCarneLeao(
            movimento.Mes,
            rendimentos,
            movimento.LivroCaixaCentavos,
            livroCaixa,
            movimento.PrevidenciaCentavos,
            movimento.PensaoCentavos,
            porDependentes,
            deducoes,
            simplificado > detalhadas,
            rendimentos - deducoes,
            tabela is null ? null : EmCentavos(tabela.Imposto(rendimentos / 100m, deducoes / 100m)),
            disponivel - livroCaixa);
    }

    private static long EmCentavos(decimal reais) => (long)Math.Round(reais * 100m, MidpointRounding.AwayFromZero);
}
