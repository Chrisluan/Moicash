using Dominio.Comum;
using Dominio.Lancamentos;

namespace Dominio.Cartoes;

public sealed class AlocacaoFatura(Cartao cartao, DateOnly? ultimaFechada)
{
    public const int MaximoMesesDeDistancia = 24;

    private readonly DateOnly primeiraAberta = ultimaFechada?.AddMonths(1) ?? cartao.PrimeiraFatura;

    public DateOnly Natural(Lancamento lancamento) => lancamento.ContaId == cartao.Id
        ? CicloDaCompra(lancamento)
        : cartao.Ciclo(lancamento.Data).AddMonths(-1);

    public DateOnly Automatica(Lancamento lancamento)
    {
        var competencia = Natural(lancamento);
        var minima = Minima(lancamento);
        return competencia < minima ? minima : competencia;
    }

    public void ExigirEscolhida(Lancamento lancamento, DateOnly competencia)
    {
        ExigirAberta(lancamento, competencia);
        if (competencia > Automatica(lancamento).AddMonths(MaximoMesesDeDistancia))
        {
            throw ErroAplicacao.Invalido("fatura_distante", "Escolha uma fatura mais próxima da data do lançamento");
        }
    }

    public void ExigirAberta(Lancamento lancamento, DateOnly competencia)
    {
        if (competencia < Minima(lancamento))
        {
            throw ErroAplicacao.Conflito("fatura_fechada", "A fatura deste lançamento está fechada. Reabra a fatura para alterar");
        }
    }

    private DateOnly Minima(Lancamento lancamento) =>
        lancamento.ContaId == cartao.Id ? primeiraAberta : ultimaFechada ?? cartao.PrimeiraFatura;

    private DateOnly CicloDaCompra(Lancamento lancamento)
    {
        var serie = lancamento.Recorrencia;
        if (serie is not { Tipo: TipoRecorrencia.Parcelada }
            || Calendario.Meses(serie.Frequencia) is not { } meses
            || lancamento.Seq is not { } seq
            || lancamento.DataPrevista != serie.DataDe(seq))
        {
            return cartao.Ciclo(lancamento.Data);
        }

        return cartao.Ciclo(serie.Ancora).AddMonths(meses * (seq - serie.AncoraSeq));
    }
}
