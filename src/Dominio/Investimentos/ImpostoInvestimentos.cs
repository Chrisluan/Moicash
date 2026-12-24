namespace Dominio.Investimentos;

public sealed record FaixaGanho(long AteCentavos, decimal Aliquota);

public sealed record RegraInvestimentos(
    DateOnly De,
    decimal Comum,
    decimal DayTrade,
    decimal Imobiliario,
    decimal Exterior,
    long IsencaoAcoesCentavos,
    long IsencaoCriptoCentavos,
    long MinimoDarfCentavos,
    IReadOnlyList<FaixaGanho> FaixasGanho)
{
    public const string DarfBolsa = "6015";
    public const string DarfGanhoCapital = "4600";

    private static readonly List<RegraInvestimentos> Vigencias =
    [
        new(
            new DateOnly(2024, 1, 1),
            0.15m,
            0.20m,
            0.20m,
            0.15m,
            2_000_000,
            3_500_000,
            1_000,
            [
                new(500_000_000, 0.15m),
                new(1_000_000_000, 0.175m),
                new(3_000_000_000, 0.20m),
                new(long.MaxValue, 0.225m),
            ]),
    ];

    public static RegraInvestimentos? Em(DateOnly data) => Vigencias.FindLast(r => r.De <= data);

    public long GanhoDeCapital(long ganho)
    {
        var imposto = 0m;
        var inicio = 0L;
        foreach (var (ate, aliquota) in FaixasGanho)
        {
            imposto += Math.Max(0, Math.Min(ganho, ate) - inicio) * aliquota;
            inicio = ate;
        }

        return Numero.Centavos(imposto);
    }
}

public sealed record ApuracaoGrupo(long ResultadoCentavos, long CompensadoCentavos, long BaseCentavos, long ImpostoCentavos, long PrejuizoCentavos);

public sealed record MesInvestimentos(
    DateOnly Mes,
    bool SemRegra,
    long VendasAcoesCentavos,
    long IsentoAcoesCentavos,
    ApuracaoGrupo Comum,
    ApuracaoGrupo DayTrade,
    ApuracaoGrupo Imobiliario,
    long RetidoUsadoCentavos,
    long DarfBolsaCentavos,
    long DarfBolsaAcumuladoCentavos,
    long VendasCriptoCentavos,
    long GanhoCriptoCentavos,
    long DarfCriptoCentavos);

public sealed record ApuracaoExterior(
    long RendimentosCentavos,
    long ResultadoVendasCentavos,
    long CompensadoCentavos,
    long BaseCentavos,
    long ImpostoCentavos,
    long PrejuizoCentavos);

public sealed record ValorNoMes(DateOnly Data, long Centavos);

public static class ImpostoInvestimentos
{
    public static List<MesInvestimentos> ApurarMeses(int ano, IReadOnlyCollection<ResultadoOperacao> resultados, IReadOnlyCollection<ValorNoMes> retidos)
    {
        var primeiro = resultados.Select(r => r.Data).Concat(retidos.Select(r => r.Data)).Append(new DateOnly(ano, 1, 1)).Min();
        var porMes = resultados.ToLookup(r => Mes(r.Data));
        var retidoPorMes = retidos.ToLookup(r => Mes(r.Data), r => r.Centavos);
        var meses = new List<MesInvestimentos>();
        var (comum, dayTrade, imobiliario, credito, acumulado) = (0L, 0L, 0L, 0L, 0L);
        for (var mes = Mes(primeiro); mes.Year <= ano; mes = mes.AddMonths(1))
        {
            var regra = RegraInvestimentos.Em(mes);
            var doMes = porMes[mes].ToList();
            credito = (mes.Month == 1 ? 0 : credito) + retidoPorMes[mes].Sum();
            var acoes = doMes.Where(r => r.Classe == ClasseAtivo.Acao).ToList();
            var vendasAcoes = acoes.Sum(r => r.AlienadoCentavos);
            var resultadoAcoes = acoes.Where(r => !r.DayTrade).Sum(r => r.ResultadoCentavos);
            var isento = regra is not null && vendasAcoes <= regra.IsencaoAcoesCentavos ? Math.Max(0, resultadoAcoes) : 0;
            var outros = doMes.Where(r => !r.DayTrade && r.Classe is ClasseAtivo.Opcao or ClasseAtivo.Etf or ClasseAtivo.Bdr);
            var grupoComum = Apurar(resultadoAcoes - isento + outros.Sum(r => r.ResultadoCentavos), comum, regra?.Comum);
            var grupoDayTrade = Apurar(
                doMes.Where(r => r.DayTrade && r.Classe != ClasseAtivo.Fii).Sum(r => r.ResultadoCentavos), dayTrade, regra?.DayTrade);
            var grupoImobiliario = Apurar(
                doMes.Where(r => r.Classe == ClasseAtivo.Fii).Sum(r => r.ResultadoCentavos), imobiliario, regra?.Imobiliario);
            (comum, dayTrade, imobiliario) = (grupoComum.PrejuizoCentavos, grupoDayTrade.PrejuizoCentavos, grupoImobiliario.PrejuizoCentavos);

            var imposto = grupoComum.ImpostoCentavos + grupoDayTrade.ImpostoCentavos + grupoImobiliario.ImpostoCentavos;
            var usado = Math.Min(imposto, credito);
            credito -= usado;
            acumulado += imposto - usado;
            var darf = regra is not null && acumulado >= regra.MinimoDarfCentavos ? acumulado : 0;
            acumulado -= darf;

            var cripto = doMes.Where(r => r.Classe == ClasseAtivo.Cripto).ToList();
            var vendasCripto = cripto.Sum(r => r.AlienadoCentavos);
            var ganhoCripto = cripto.Sum(r => Math.Max(0, r.ResultadoCentavos));
            if (mes.Year == ano)
            {
                meses.Add(new MesInvestimentos(
                    mes,
                    regra is null,
                    vendasAcoes,
                    isento,
                    grupoComum,
                    grupoDayTrade,
                    grupoImobiliario,
                    usado,
                    darf,
                    acumulado,
                    vendasCripto,
                    ganhoCripto,
                    regra is not null && vendasCripto > regra.IsencaoCriptoCentavos ? regra.GanhoDeCapital(ganhoCripto) : 0));
            }
        }

        return meses;
    }

    public static ApuracaoExterior ApurarExterior(
        int ano,
        IReadOnlyCollection<ResultadoOperacao> resultados,
        IReadOnlyCollection<ValorNoMes> rendimentos)
    {
        var vendas = resultados.Where(r => r.Classe == ClasseAtivo.Exterior).ToLookup(r => r.Data.Year, r => r.ResultadoCentavos);
        var recebidos = rendimentos.ToLookup(r => r.Data.Year, r => r.Centavos);
        var prejuizo = 0L;
        for (var anterior = vendas.Select(v => v.Key).Concat(recebidos.Select(r => r.Key)).Append(ano).Min(); anterior < ano; anterior++)
        {
            prejuizo = Apurar(vendas[anterior].Sum() + recebidos[anterior].Sum(), prejuizo, RegraDoAno(anterior)).PrejuizoCentavos;
        }

        var atual = Apurar(vendas[ano].Sum() + recebidos[ano].Sum(), prejuizo, RegraDoAno(ano));
        return new ApuracaoExterior(
            recebidos[ano].Sum(), vendas[ano].Sum(), atual.CompensadoCentavos, atual.BaseCentavos, atual.ImpostoCentavos, atual.PrejuizoCentavos);
    }

    private static decimal? RegraDoAno(int ano) => RegraInvestimentos.Em(new DateOnly(ano, 12, 31))?.Exterior;

    private static ApuracaoGrupo Apurar(long resultado, long prejuizo, decimal? aliquota)
    {
        var compensado = Math.Min(Math.Max(0, resultado), prejuizo);
        var tributavel = Math.Max(0, resultado) - compensado;
        return new ApuracaoGrupo(
            resultado,
            compensado,
            tributavel,
            Numero.Centavos(tributavel * (aliquota ?? 0m)),
            prejuizo - compensado + Math.Max(0, -resultado));
    }

    private static DateOnly Mes(DateOnly data) => new(data.Year, data.Month, 1);
}
