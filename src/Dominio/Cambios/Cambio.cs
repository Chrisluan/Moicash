using System.Globalization;
using Dominio.Cadastros;
using Dominio.Comum;

namespace Dominio.Cambios;

public sealed class Cambio : EntidadeTenant
{
    private const decimal Maximo = 1_000_000m;
    private const int Casas = 10;

    public string Moeda { get; set; } = string.Empty;

    public DateOnly Data { get; set; }

    public decimal Valor { get; set; }

    public void Definir(string moeda, DateOnly data, string valor)
    {
        Moeda = Conta.ValidarMoeda(moeda);
        if (Moeda == Conta.MoedaPadrao)
        {
            throw ErroAplicacao.Invalido("moeda_invalida", $"Informe a cotação de uma moeda diferente de {Conta.MoedaPadrao}");
        }

        Data = data;
        Valor = LerValor(valor);
    }

    public long Converter(long centavos) => (long)Math.Round(centavos * Valor, MidpointRounding.AwayFromZero);

    public string ValorEmTexto() => Valor.ToString("0.##########", CultureInfo.InvariantCulture);

    private static decimal LerValor(string texto) =>
        decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor)
            && valor is > 0 and <= Maximo && valor.Scale <= Casas
            ? valor
            : throw ErroAplicacao.Invalido("cotacao_invalida", "Informe uma cotação maior que zero");
}
