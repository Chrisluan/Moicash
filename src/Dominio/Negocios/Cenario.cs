using Dominio.Cadastros;
using Dominio.Comum;

namespace Dominio.Negocios;

public sealed record MesProjetado(DateOnly Mes, long ReceitasCentavos, long DespesasCentavos, long SaldoCentavos, long SaldoSemMudancasCentavos);

public sealed class Cenario : Cadastro
{
    public const int MesesProjetados = 12;

    private const int CemPorCento = 10_000;
    private const int MaximoVariacao = 100_000;
    private const long MaximoExtra = 9_999_999_999_999;

    private static readonly int[] Bases = [3, 6, 12];

    public int MesesBase { get; set; }

    public int VariacaoReceitas { get; set; }

    public int VariacaoDespesas { get; set; }

    public long ReceitaExtraCentavos { get; set; }

    public long DespesaExtraCentavos { get; set; }

    public void Definir(int mesesBase, int variacaoReceitas, int variacaoDespesas, long receitaExtra, long despesaExtra)
    {
        if (!Bases.Contains(mesesBase))
        {
            throw ErroAplicacao.Invalido("base_invalida", "Use a média de 3, 6 ou 12 meses");
        }

        if (variacaoReceitas is < -CemPorCento or > MaximoVariacao || variacaoDespesas is < -CemPorCento or > MaximoVariacao)
        {
            throw ErroAplicacao.Invalido("variacao_invalida", "Use uma variação de -100% a 1.000%");
        }

        if (receitaExtra is < 0 or > MaximoExtra || despesaExtra is < 0 or > MaximoExtra)
        {
            throw ErroAplicacao.Invalido("valor_invalido", "Informe valores extras positivos");
        }

        (MesesBase, VariacaoReceitas, VariacaoDespesas) = (mesesBase, variacaoReceitas, variacaoDespesas);
        (ReceitaExtraCentavos, DespesaExtraCentavos) = (receitaExtra, despesaExtra);
    }

    public List<MesProjetado> Projetar(DateOnly primeiroMes, long saldo, long receitaMedia, long despesaMedia)
    {
        var receitas = Variar(receitaMedia, VariacaoReceitas) + ReceitaExtraCentavos;
        var despesas = Variar(despesaMedia, VariacaoDespesas) - DespesaExtraCentavos;
        return Enumerable.Range(0, MesesProjetados)
            .Select(m => new MesProjetado(
                primeiroMes.AddMonths(m),
                receitas,
                despesas,
                saldo + ((m + 1) * (receitas + despesas)),
                saldo + ((m + 1) * (receitaMedia + despesaMedia))))
            .ToList();
    }

    private static long Variar(long valor, int variacao) =>
        (long)Math.Round(valor * (1m + ((decimal)variacao / CemPorCento)), MidpointRounding.AwayFromZero);
}
