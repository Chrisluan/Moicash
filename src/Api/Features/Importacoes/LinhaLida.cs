using Dominio.Lancamentos;

namespace Api.Features.Importacoes;

public sealed record ItemLido(
    long? ValorCentavos,
    TipoItem? Tipo = null,
    string Categoria = "",
    string Centro = "",
    string Projeto = "",
    string ContaDestino = "",
    long? ValorDestinoCentavos = null);

public sealed record LinhaLida(int Numero, DateOnly? Data, string Descricao, List<ItemLido> Itens)
{
    public bool Realizada { get; init; } = true;

    public DateOnly? Efetiva { get; init; }

    public DateOnly? Competencia { get; init; }

    public string Conta { get; init; } = string.Empty;

    public string Contato { get; init; } = string.Empty;

    public string Tags { get; init; } = string.Empty;

    public string Observacao { get; init; } = string.Empty;

    public string Fitid { get; init; } = string.Empty;

    public bool Exportada { get; init; }
}
