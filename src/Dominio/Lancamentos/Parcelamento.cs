using Dominio.Comum;

namespace Dominio.Lancamentos;

public static class Parcelamento
{
    public static long Valor(long total, int seq, int parcelas)
    {
        var parcela = total / parcelas;
        if (parcela == 0)
        {
            throw ErroAplicacao.Invalido("valor_insuficiente", "O valor é menor que um centavo por parcela");
        }

        return seq == 1 ? total - (parcela * (parcelas - 1)) : parcela;
    }
}
