using System.Globalization;
using Dominio.Comum;

namespace Dominio.Negocios;

public enum SituacaoProposta
{
    Rascunho,
    Enviada,
    Recusada,
    Vendida,
}

public sealed record ItemProposta(string Descricao, string Quantidade, long ValorUnitarioCentavos)
{
    private const decimal MaximoQuantidade = 1_000_000m;
    private const int Casas = 10;
    private const int TamanhoDescricao = 200;

    public long TotalCentavos() => (long)Math.Round(LerQuantidade() * ValorUnitarioCentavos, MidpointRounding.AwayFromZero);

    public ItemProposta Validar()
    {
        var descricao = Descricao.Trim();
        if (descricao.Length is 0 or > TamanhoDescricao || ValorUnitarioCentavos is < 0 or > Proposta.MaximoCentavos)
        {
            throw ErroAplicacao.Invalido("item_invalido", "Confira a descrição e o valor de cada item");
        }

        return new ItemProposta(descricao, LerQuantidade().ToString("0.##########", CultureInfo.InvariantCulture), ValorUnitarioCentavos);
    }

    private decimal LerQuantidade() =>
        decimal.TryParse(Quantidade, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor)
            && valor is > 0 and <= MaximoQuantidade && valor.Scale <= Casas
            ? valor
            : throw ErroAplicacao.Invalido("quantidade_invalida", "Informe uma quantidade maior que zero");
}

public sealed class Proposta : EntidadeTenant
{
    public const long MaximoCentavos = 9_999_999_999_999;
    public const int TamanhoTitulo = 120;
    public const int TamanhoObservacao = 1000;

    private const int MaximoItens = 100;

    public int Numero { get; set; }

    public string Titulo { get; set; } = string.Empty;

    public Guid ContatoId { get; set; }

    public DateOnly Data { get; set; }

    public DateOnly? ValidaAte { get; set; }

    public List<ItemProposta> Itens { get; set; } = [];

    public long DescontoCentavos { get; set; }

    public long TotalCentavos { get; set; }

    public string? Observacao { get; set; }

    public SituacaoProposta Situacao { get; set; }

    public DateOnly? VendidaEm { get; set; }

    public Guid? LancamentoId { get; set; }

    public void Definir(string titulo, DateOnly data, DateOnly? validaAte, IReadOnlyList<ItemProposta> itens, long desconto, string? observacao)
    {
        ExigirAberta();
        var limpo = titulo.Trim();
        if (limpo.Length is 0 or > TamanhoTitulo)
        {
            throw ErroAplicacao.Invalido("titulo_invalido", $"Informe um título com até {TamanhoTitulo} caracteres");
        }

        if (validaAte < data)
        {
            throw ErroAplicacao.Invalido("validade_invalida", "A validade precisa ser depois da data da proposta");
        }

        if (itens.Count is 0 or > MaximoItens)
        {
            throw ErroAplicacao.Invalido("itens_invalidos", $"Inclua de 1 a {MaximoItens} itens");
        }

        var validos = itens.Select(i => i.Validar()).ToList();
        var bruto = validos.Sum(i => (decimal)i.TotalCentavos());
        if (desconto < 0 || desconto >= bruto || bruto > MaximoCentavos)
        {
            throw ErroAplicacao.Invalido("total_invalido", "O total da proposta precisa ser maior que zero");
        }

        (Titulo, Data, ValidaAte, Itens) = (limpo, data, validaAte, validos);
        (DescontoCentavos, TotalCentavos, Observacao) = (desconto, (long)bruto - desconto, Cadastros.Contato.Opcional(observacao, TamanhoObservacao));
    }

    public void Mudar(SituacaoProposta situacao)
    {
        ExigirAberta();
        Situacao = situacao == SituacaoProposta.Vendida
            ? throw ErroAplicacao.Invalido("situacao_invalida", "Registre a venda para concluir a proposta")
            : situacao;
    }

    public void Vender(Guid lancamentoId, DateOnly data)
    {
        ExigirAberta();
        (Situacao, LancamentoId, VendidaEm) = (SituacaoProposta.Vendida, lancamentoId, data);
    }

    public void Reabrir() => (Situacao, LancamentoId, VendidaEm) = (SituacaoProposta.Enviada, null, null);

    public void ExigirAberta()
    {
        if (Situacao == SituacaoProposta.Vendida)
        {
            throw ErroAplicacao.Conflito("proposta_vendida", "Uma proposta vendida não pode mudar. Exclua os lançamentos da venda para reabrir");
        }
    }
}
