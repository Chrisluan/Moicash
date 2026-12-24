using System.ComponentModel.DataAnnotations;
using Dominio.Importacoes;
using Dominio.Lancamentos;

namespace Api.Features.Importacoes;

public enum SituacaoImportacao
{
    Nova,
    Casada,
    Repetida,
    Invalida,
}

public sealed record LinhaImportar(
    int Numero,
    [property: Required, StringLength(Importacao.TamanhoChave, MinimumLength = 1)] string Chave,
    Guid ContaId,
    DateOnly DataPrevista,
    string Descricao,
    IReadOnlyList<ModeloItem> Itens,
    DateOnly? DataEfetiva = null,
    DateOnly? DataCompetencia = null,
    Guid? ContatoId = null,
    IReadOnlyList<Guid>? TagIds = null,
    string? Observacao = null,
    Guid? LancamentoId = null)
{
    public DateOnly DataReal() => DataEfetiva ?? DataPrevista;

    public long Valor() => Itens.Sum(i => i.ValorCentavos);

    public ModeloLancamento ComoModelo() => new(ContaId, Descricao, Itens, ContatoId, null, Observacao, TagIds ?? []);
}

public sealed record DadosImportacao(
    [property: Required, MinLength(1), MaxLength(200)] IReadOnlyList<LinhaImportar> Linhas,
    bool Conciliar = false);

public sealed record CasamentoPrevia(Guid LancamentoId, DateOnly Data, string Descricao, bool Confirmado);

public sealed record LinhaPrevia(
    int Numero,
    SituacaoImportacao Situacao,
    DateOnly? Data,
    string Descricao,
    long? ValorCentavos,
    IReadOnlyList<string> Avisos,
    LinhaImportar? Dados,
    CasamentoPrevia? Casamento);

public sealed record PreviaImportacao(IReadOnlyList<LinhaPrevia> Linhas);

public sealed record ResultadoImportacao(int Criados, int Casados, int Repetidos);
