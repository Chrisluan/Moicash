using Dominio.Comum;

namespace Dominio.Lancamentos;

public enum TipoItem
{
    Receita,
    Despesa,
    Transferencia,
}

public enum FormaPagamento
{
    Dinheiro,
    Pix,
    Debito,
    Credito,
    Boleto,
    Transferencia,
    Cheque,
    Outro,
}

public sealed record ModeloItem(
    TipoItem Tipo,
    long ValorCentavos,
    Guid? CategoriaId = null,
    Guid? CentroId = null,
    Guid? ProjetoId = null,
    Guid? ContaDestinoId = null,
    long? ValorDestinoCentavos = null);

public sealed record ModeloLancamento(
    Guid ContaId,
    string Descricao,
    IReadOnlyList<ModeloItem> Itens,
    Guid? ContatoId,
    FormaPagamento? FormaPagamento,
    string? Observacao,
    IReadOnlyList<Guid> TagIds)
{
    public const int TamanhoDescricao = 200;
    public const int TamanhoObservacao = 2000;
    public const int MaximoItens = 50;
    public const int MaximoTags = 20;
    public const long ValorMaximo = 10_000_000_000_000;

    public ModeloLancamento Validar()
    {
        var descricao = Descricao?.Trim() ?? string.Empty;
        Exigir(descricao.Length is > 0 and <= TamanhoDescricao, "descricao_invalida", $"Informe uma descrição com até {TamanhoDescricao} caracteres");
        Exigir(Observacao is null || Observacao.Length <= TamanhoObservacao, "observacao_longa", $"Use até {TamanhoObservacao} caracteres na observação");
        Exigir(Itens is { Count: > 0 and <= MaximoItens }, "itens_invalidos", $"Informe de 1 a {MaximoItens} itens");
        Exigir(TagIds.Count <= MaximoTags, "tags_demais", $"Use até {MaximoTags} tags");
        foreach (var item in Itens!)
        {
            ValidarItem(item);
        }

        return this with
        {
            Descricao = descricao,
            Observacao = string.IsNullOrWhiteSpace(Observacao) ? null : Observacao.Trim(),
            TagIds = TagIds.Distinct().ToList(),
        };
    }

    public ModeloLancamento ComDestinos(IReadOnlyDictionary<Guid, string> moedas) => this with
    {
        Itens = Itens.Select(item => ComDestino(item, moedas)).ToList(),
    };

    public ModeloLancamento ComValor(long valorCentavos)
    {
        Exigir(Itens.Count == 1, "valor_exige_itens", "Este lançamento tem vários itens. Edite os itens para mudar o valor");
        var unico = Itens[0];
        if (unico.ValorCentavos == valorCentavos)
        {
            return this;
        }

        return this with { Itens = [unico with { ValorCentavos = valorCentavos, ValorDestinoCentavos = null }] };
    }

    public ModeloLancamento Trocar(Guid origem, Guid destino) => this with
    {
        ContatoId = ContatoId == origem ? destino : ContatoId,
        TagIds = TagIds.Select(t => t == origem ? destino : t).Distinct().ToList(),
        Itens = Itens.Select(i => i with
        {
            CategoriaId = i.CategoriaId == origem ? destino : i.CategoriaId,
            CentroId = i.CentroId == origem ? destino : i.CentroId,
            ProjetoId = i.ProjetoId == origem ? destino : i.ProjetoId,
        }).ToList(),
    };

    public ModeloLancamento Parcela(int seq, int parcelas) => this with
    {
        Itens = Itens.Select(item => item with
        {
            ValorCentavos = Parcelamento.Valor(item.ValorCentavos, seq, parcelas),
            ValorDestinoCentavos = item.ValorDestinoCentavos is { } destino
                ? Parcelamento.Valor(destino, seq, parcelas)
                : null,
        }).ToList(),
    };

    private void ValidarItem(ModeloItem item)
    {
        Exigir(item is not null, "itens_invalidos", "Informe todos os itens");
        var transferencia = item!.Tipo == TipoItem.Transferencia;
        Exigir(item.ValorCentavos is not 0 and >= -ValorMaximo and <= ValorMaximo, "valor_invalido", "Informe um valor válido");
        Exigir(item.ValorCentavos > 0 == (item.Tipo == TipoItem.Receita), "sinal_invalido", "Receita é positiva; despesa e transferência são negativas");
        Exigir(item.ValorDestinoCentavos is null or (> 0 and <= ValorMaximo), "valor_invalido", "Informe um valor de destino válido");
        Exigir(transferencia == item.ContaDestinoId.HasValue, "destino_invalido", "Informe a conta de destino somente em transferência");
        Exigir(transferencia || item.ValorDestinoCentavos is null, "destino_invalido", "Somente transferência tem valor de destino");
        Exigir(item.ContaDestinoId != ContaId, "destino_igual_origem", "Escolha uma conta de destino diferente da origem");
        Exigir(!transferencia || item.CategoriaId is null, "categoria_em_transferencia", "Transferência não tem categoria");
    }

    private ModeloItem ComDestino(ModeloItem item, IReadOnlyDictionary<Guid, string> moedas)
    {
        if (item.ContaDestinoId is not { } destino)
        {
            return item;
        }

        var mesmaMoeda = moedas[ContaId] == moedas[destino];
        Exigir(mesmaMoeda || item.ValorDestinoCentavos is not null, "valor_destino_ausente", "Informe o valor na moeda da conta de destino");
        Exigir(
            !mesmaMoeda || item.ValorDestinoCentavos is null || item.ValorDestinoCentavos == -item.ValorCentavos,
            "valor_destino_divergente",
            "Na mesma moeda, o valor de destino deve ser igual ao da origem");
        return item with { ValorDestinoCentavos = item.ValorDestinoCentavos ?? -item.ValorCentavos };
    }

    private static void Exigir(bool condicao, string codigo, string mensagem)
    {
        if (!condicao)
        {
            throw ErroAplicacao.Invalido(codigo, mensagem);
        }
    }
}
