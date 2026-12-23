namespace Dominio.Cartoes;

public sealed record SomaFatura(long LancadoCentavos, long PagoCentavos, long AgendadoCentavos);

public sealed record PosicaoFatura(
    Guid? FaturaId,
    DateOnly Competencia,
    DateOnly Fechamento,
    DateOnly Vencimento,
    EstadoFatura Estado,
    long SaldoAnteriorCentavos,
    SomaFatura Soma)
{
    public long TotalCentavos => SaldoAnteriorCentavos + Soma.LancadoCentavos;

    public long RestanteCentavos => TotalCentavos - Soma.PagoCentavos - Soma.AgendadoCentavos;
}

public sealed record PagamentoPrevisto(PosicaoFatura Fatura, long ValorCentavos);

public static class QuadroFaturas
{
    private static readonly SomaFatura Zerada = new(0, 0, 0);

    public static List<PosicaoFatura> Montar(
        Cartao cartao,
        IEnumerable<Fatura> faturas,
        IReadOnlyDictionary<Guid, SomaFatura> somas,
        DateOnly ate)
    {
        var porCompetencia = faturas.ToDictionary(f => f.Competencia);
        var ultima = porCompetencia.Keys.Append(Cartao.Mes(ate)).Append(cartao.PrimeiraFatura).Max();
        var saldo = -cartao.Conta.SaldoInicialCentavos;
        var quadro = new List<PosicaoFatura>();
        for (var competencia = cartao.PrimeiraFatura; competencia <= ultima; competencia = competencia.AddMonths(1))
        {
            var fatura = porCompetencia.GetValueOrDefault(competencia);
            var posicao = new PosicaoFatura(
                fatura?.Id,
                competencia,
                fatura?.Fechamento ?? cartao.Fechamento(competencia),
                fatura?.Vencimento ?? cartao.Vencimento(competencia),
                fatura?.Estado ?? EstadoFatura.Aberta,
                saldo,
                fatura is null ? Zerada : somas.GetValueOrDefault(fatura.Id, Zerada));
            quadro.Add(posicao);
            saldo = posicao.RestanteCentavos;
        }

        return quadro;
    }

    public static IEnumerable<PagamentoPrevisto> Prever(IEnumerable<PosicaoFatura> quadro, DateOnly hoje)
    {
        var quitado = 0L;
        foreach (var fatura in quadro)
        {
            var valor = fatura.RestanteCentavos - quitado;
            if (fatura.Vencimento >= hoje && valor > 0)
            {
                yield return new PagamentoPrevisto(fatura, valor);
                quitado += valor;
            }
        }
    }

    public static long? Disponivel(Cartao cartao, long emAbertoCentavos, PosicaoFatura atual) => cartao.TipoLimite switch
    {
        TipoLimite.Total => cartao.LimiteCentavos - emAbertoCentavos,
        TipoLimite.Mensal => cartao.LimiteCentavos - atual.TotalCentavos,
        _ => null,
    };
}
