using System.Text.RegularExpressions;
using Dominio.Comum;

namespace Dominio.Cadastros;

public enum TipoConta
{
    Corrente,
    Dinheiro,
    Cartao,
    Poupanca,
    Investimento,
    Ativo,
    Passivo,
}

public sealed partial class Conta : Cadastro
{
    public const string MoedaPadrao = "BRL";
    public const int TamanhoCodigoContabil = 30;

    public TipoConta Tipo { get; set; }

    public string Moeda { get; set; } = MoedaPadrao;

    public long SaldoInicialCentavos { get; set; }

    public DateOnly SaldoInicialData { get; set; }

    public bool IncluirNoTotal { get; set; } = true;

    public string? CodigoContabil { get; set; }

    public static string ValidarMoeda(string? moeda) =>
        moeda is not null && CodigoMoeda().IsMatch(moeda)
            ? moeda
            : throw ErroAplicacao.Invalido("moeda_invalida", "Informe a moeda com 3 letras maiúsculas");

    [GeneratedRegex("^[A-Z]{3}\\z")]
    private static partial Regex CodigoMoeda();
}
