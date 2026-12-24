using System.Globalization;
using Dominio.Cadastros;
using Dominio.Comum;

namespace Dominio.Investimentos;

public enum ClasseAtivo
{
    Acao,
    Opcao,
    Fii,
    Etf,
    Bdr,
    RendaFixa,
    Tesouro,
    Fundo,
    Previdencia,
    Cripto,
    Exterior,
    Imovel,
}

public sealed class Ativo : Cadastro
{
    public const int TamanhoCodigo = 20;

    public string? Codigo { get; set; }

    public ClasseAtivo Classe { get; set; }

    public string Moeda { get; set; } = Conta.MoedaPadrao;

    public bool EmBolsa => Classe is ClasseAtivo.Acao or ClasseAtivo.Opcao or ClasseAtivo.Fii or ClasseAtivo.Etf or ClasseAtivo.Bdr;

    public void Definir(string? codigo, ClasseAtivo classe, string moeda)
    {
        Codigo = Contato.Opcional(codigo, TamanhoCodigo)?.ToUpperInvariant();
        Classe = classe;
        Moeda = Conta.ValidarMoeda(moeda);
        if (Moeda != Conta.MoedaPadrao && Classe is not (ClasseAtivo.Exterior or ClasseAtivo.Imovel))
        {
            throw ErroAplicacao.Invalido("moeda_invalida", "Só investimentos no exterior e imóveis podem usar outra moeda");
        }
    }
}

public sealed class Cotacao : EntidadeTenant
{
    public Guid AtivoId { get; set; }

    public DateOnly Data { get; set; }

    public decimal Valor { get; set; }
}

public sealed class AlvoAlocacao : EntidadeTenant
{
    public ClasseAtivo Classe { get; set; }

    public int Percentual { get; set; }
}

public sealed class IndiceMensal
{
    public const int TamanhoCodigo = 10;

    public string Codigo { get; set; } = string.Empty;

    public DateOnly Mes { get; set; }

    public decimal Percentual { get; set; }
}

public static class Numero
{
    public const decimal Maximo = 1_000_000_000_000m;

    private const int Casas = 10;

    public static decimal Ler(string? texto) =>
        decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor)
            && valor is > 0 and <= Maximo && valor.Scale <= Casas
            ? valor
            : throw ErroAplicacao.Invalido("numero_invalido", "Informe um número maior que zero, com até 10 casas decimais");

    public static string Texto(decimal valor) => valor.ToString("0.##########", CultureInfo.InvariantCulture);

    public static decimal Limitar(decimal valor) => Math.Round(valor, Casas, MidpointRounding.AwayFromZero);

    public static long Centavos(decimal valor) => (long)Math.Round(valor, MidpointRounding.AwayFromZero);
}
