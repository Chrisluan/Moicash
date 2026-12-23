using Dominio.Cadastros;
using Dominio.Comum;

namespace Dominio.Cartoes;

public enum TipoLimite
{
    Total,
    Mensal,
    Indefinido,
}

public sealed class Cartao : EntidadeTenant
{
    public const int TamanhoTitular = 120;
    public const int MaximoAdicionais = 20;
    public const int MaximoDiasFechamento = 28;
    public const long LimiteMaximo = 10_000_000_000_000;

    public Conta Conta { get; set; } = null!;

    public TipoLimite TipoLimite { get; set; }

    public long? LimiteCentavos { get; set; }

    public int DiaVencimento { get; set; }

    public int DiasFechamento { get; set; }

    public Guid? ContaPagamentoId { get; set; }

    public string? Titular { get; set; }

    public List<string> Adicionais { get; set; } = [];

    public DateOnly PrimeiraFatura { get; set; }

    public static DateOnly Mes(DateOnly data) => new(data.Year, data.Month, 1);

    public DateOnly Vencimento(DateOnly competencia) => new(
        competencia.Year,
        competencia.Month,
        Math.Min(DiaVencimento, DateTime.DaysInMonth(competencia.Year, competencia.Month)));

    public DateOnly Fechamento(DateOnly competencia) => Vencimento(competencia).AddDays(-DiasFechamento);

    public DateOnly Ciclo(DateOnly data)
    {
        var competencia = Mes(data);
        while (data >= Fechamento(competencia))
        {
            competencia = competencia.AddMonths(1);
        }

        return competencia;
    }

    public void DefinirCiclo(int diaVencimento, int diasFechamento)
    {
        Exigir(diaVencimento is >= 1 and <= 31, "vencimento_invalido", "Informe um dia de vencimento de 1 a 31");
        Exigir(
            diasFechamento is >= 1 and <= MaximoDiasFechamento,
            "fechamento_invalido",
            $"A fatura fecha de 1 a {MaximoDiasFechamento} dias antes do vencimento");
        DiaVencimento = diaVencimento;
        DiasFechamento = diasFechamento;
    }

    public void DefinirLimite(TipoLimite tipo, long? limiteCentavos)
    {
        var valido = tipo == TipoLimite.Indefinido ? limiteCentavos is null : limiteCentavos is >= 0 and <= LimiteMaximo;
        Exigir(valido, "limite_invalido", "Informe o limite, exceto quando ele for indefinido");
        TipoLimite = tipo;
        LimiteCentavos = limiteCentavos;
    }

    public void DefinirPessoas(string? titular, IReadOnlyList<string>? adicionais)
    {
        var limpo = titular?.Trim();
        var nomes = (adicionais ?? []).Select(a => a?.Trim() ?? string.Empty).Where(a => a.Length > 0).Distinct().ToList();
        Exigir(
            (limpo?.Length ?? 0) <= TamanhoTitular && nomes.TrueForAll(n => n.Length <= TamanhoTitular),
            "titular_invalido",
            $"Use até {TamanhoTitular} caracteres em cada nome");
        Exigir(nomes.Count <= MaximoAdicionais, "adicionais_demais", $"Informe até {MaximoAdicionais} adicionais");
        Titular = string.IsNullOrEmpty(limpo) ? null : limpo;
        Adicionais = nomes;
    }

    private static void Exigir(bool condicao, string codigo, string mensagem)
    {
        if (!condicao)
        {
            throw ErroAplicacao.Invalido(codigo, mensagem);
        }
    }
}
