using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace Api.Features.Sincronizacao;

public enum AcaoSync
{
    Criar,
    Editar,
    Excluir,
}

public enum EstadoSync
{
    Aplicada,
    Conflito,
    Rejeitada,
}

public sealed record Mudanca(string Entidade, Guid Id, long Rev, object? Dados);

public sealed record RespostaMudancas(
    IReadOnlyList<Mudanca> Mudancas,
    long Rev,
    bool TemMais,
    int Permissao,
    bool Ressincronizar);

public sealed record ConsultaMudancas(
    [property: Range(0, long.MaxValue)][property: DefaultValue(0L)] long Desde = 0,
    [property: Range(1, 500)][property: DefaultValue(500)] int Limite = 500,
    int? Permissao = null);

public sealed record OperacaoSync(
    Guid OpId,
    [property: Required, StringLength(60)] string Entidade,
    Guid Id,
    AcaoSync Acao,
    long? RevBase = null,
    JsonElement? Dados = null);

public sealed record LoteSync([property: Required, MaxLength(100)] IReadOnlyList<OperacaoSync> Operacoes);

public sealed record ResultadoSync(Guid OpId, EstadoSync Estado, string? Codigo, string? Mensagem, object? Atual);

public sealed record RespostaLote(IReadOnlyList<ResultadoSync> Resultados);
