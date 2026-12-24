using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Dominio.Anexos;
using Dominio.Cartoes;
using Dominio.Lancamentos;

namespace Api.Features.Lancamentos;

public enum AcaoLote
{
    Confirmar,
    Editar,
    Excluir,
}

public sealed record DadosRecorrencia(
    TipoRecorrencia Tipo,
    Frequencia Frequencia,
    int? Parcelas = null,
    AjusteFimDeSemana FimDeSemana = AjusteFimDeSemana.Manter);

public sealed record DadosLancamento(
    Guid ContaId,
    DateOnly DataPrevista,
    string Descricao,
    IReadOnlyList<ModeloItem> Itens,
    DateOnly? DataEfetiva = null,
    DateOnly? DataCompetencia = null,
    Guid? ContatoId = null,
    FormaPagamento? FormaPagamento = null,
    string? Observacao = null,
    IReadOnlyList<Guid>? TagIds = null,
    DadosRecorrencia? Recorrencia = null,
    EscopoSerie Escopo = EscopoSerie.Este,
    DateOnly? Fatura = null,
    Guid? Id = null)
{
    public ModeloLancamento ComoModelo() =>
        new(ContaId, Descricao, Itens, ContatoId, FormaPagamento, Observacao, TagIds ?? []);
}

public sealed record DadosExclusao(EscopoSerie Escopo = EscopoSerie.Este);

public sealed record ConfirmacaoLancamento(DateOnly? DataEfetiva = null, long? ValorCentavos = null);

public sealed record DadosConciliacao(Guid ContaId, bool Conciliado = true);

public sealed record DadosConciliacaoLote([property: Required, MinLength(1), MaxLength(500)] IReadOnlyList<AlvoLote> Alvos);

public sealed record ItemConciliacao(Guid LancamentoId, long Rev, DateOnly Data, string Descricao, long ValorCentavos);

public sealed record Conciliacao(long SaldoConciliadoCentavos, IReadOnlyList<ItemConciliacao> Itens, bool TemMais);

public sealed record DadosEstorno(DateOnly? Data = null, Guid? Id = null);

public sealed record DadosOrdem([property: Required, MinLength(1), MaxLength(200)] IReadOnlyList<Guid> Ids);

public sealed record AlvoLote(Guid Id, long Rev);

public sealed record EdicaoLote(
    Guid? ContaId = null,
    Guid? CategoriaId = null,
    Guid? CentroId = null,
    Guid? ProjetoId = null,
    Guid? ContatoId = null,
    FormaPagamento? FormaPagamento = null);

public sealed record DadosLote(
    AcaoLote Acao,
    [property: Required, MinLength(1), MaxLength(100)] IReadOnlyList<AlvoLote> Alvos,
    EdicaoLote? Edicao = null);

public sealed record ItemResumo(
    TipoItem Tipo,
    long ValorCentavos,
    Guid? CategoriaId,
    Guid? CentroId,
    Guid? ProjetoId,
    Guid? ContaDestinoId,
    long? ValorDestinoCentavos,
    bool ConciliadoDestino);

public sealed record SerieResumo(Guid Id, int Seq, TipoRecorrencia Tipo, Frequencia Frequencia, int? Parcelas);

public sealed record FaturaDoLancamento(Guid Id, Guid CartaoId, DateOnly Competencia, bool Escolhida, bool Fechada);

public sealed record AnexoResumo(Guid Id, string Nome, string TipoConteudo, long TamanhoBytes)
{
    public static AnexoResumo De(Anexo anexo) => new(anexo.Id, anexo.Nome, anexo.TipoConteudo, anexo.TamanhoBytes);
}

public sealed record LancamentoResumo(
    Guid Id,
    long Rev,
    Guid ContaId,
    long ValorCentavos,
    DateOnly DataPrevista,
    DateOnly? DataEfetiva,
    DateOnly DataCompetencia,
    int Ordem,
    string Descricao,
    StatusLancamento Status,
    Guid? ContatoId,
    FormaPagamento? FormaPagamento,
    string? Observacao,
    bool Estornado,
    Guid? EstornoDeId,
    SerieResumo? Serie,
    FaturaDoLancamento? Fatura,
    IReadOnlyList<ItemResumo> Itens,
    IReadOnlyList<Guid> TagIds,
    IReadOnlyList<AnexoResumo> Anexos)
{
    public static LancamentoResumo De(Lancamento lancamento, DateOnly hoje) => new(
        lancamento.Id,
        lancamento.Rev,
        lancamento.ContaId,
        lancamento.ValorCentavos,
        lancamento.DataPrevista,
        lancamento.DataEfetiva,
        lancamento.DataCompetencia,
        lancamento.Ordem,
        lancamento.Descricao,
        lancamento.Status(hoje),
        lancamento.ContatoId,
        lancamento.FormaPagamento,
        lancamento.Observacao,
        lancamento.Estornado,
        lancamento.EstornoDeId,
        lancamento.Recorrencia is { } serie
            ? new(serie.Id, lancamento.Seq!.Value, serie.Tipo, serie.Frequencia, serie.Parcelas)
            : null,
        lancamento.Fatura is { } fatura
            ? new(fatura.Id, fatura.ContaId, fatura.Competencia, lancamento.FaturaManual, fatura.Estado == EstadoFatura.Fechada)
            : null,
        lancamento.ItensAtivos.Select(i => new ItemResumo(
            i.Tipo,
            i.ValorCentavos,
            i.CategoriaId,
            i.CentroId,
            i.ProjetoId,
            i.ContaDestinoId,
            i.ValorDestinoCentavos,
            i.ConciliadoDestinoEm is not null)).ToList(),
        lancamento.Tags.Select(t => t.TagId).ToList(),
        lancamento.Anexos.Where(a => a.ExcluidoEm is null).OrderBy(a => a.Id).Select(AnexoResumo.De).ToList());
}

public sealed record ConsultaLancamentos(
    DateOnly? De,
    DateOnly? Ate,
    Guid? ContaId,
    Guid? CategoriaId,
    Guid? CentroId,
    Guid? ProjetoId,
    Guid? ContatoId,
    Guid? TagId,
    Guid? FaturaId,
    string? Tipo,
    string? Status,
    [property: StringLength(100)] string? Busca,
    string? Cursor,
    [property: Range(1, 200)][property: DefaultValue(50)] int Limite = 50);

public sealed record PaginaLancamentos(IReadOnlyList<LancamentoResumo> Itens, string? Proximo);

public sealed record ConsultaExtrato(
    DateOnly De,
    DateOnly Ate,
    string? Cursor,
    [property: Range(1, 200)][property: DefaultValue(100)] int Limite = 100);

public sealed record LinhaExtrato(
    Guid Id,
    Guid? LancamentoId,
    long Rev,
    DateOnly Data,
    DateOnly DataOriginal,
    string Descricao,
    long ValorCentavos,
    StatusLancamento Status,
    bool Origem,
    Guid? CartaoId,
    long SaldoConfirmadoCentavos,
    long SaldoProjetadoCentavos);

public sealed record Extrato(
    long SaldoAnteriorConfirmadoCentavos,
    long SaldoAnteriorProjetadoCentavos,
    IReadOnlyList<LinhaExtrato> Itens,
    string? Proximo);

public sealed record SaldoConta(Guid ContaId, long ConfirmadoCentavos, long ProjetadoCentavos);

public sealed record TotalMoeda(string Moeda, long ConfirmadoCentavos, long ProjetadoCentavos);

public sealed record TotalConsolidado(long ConfirmadoCentavos, long ProjetadoCentavos, IReadOnlyList<string> SemCotacao);

public sealed record Saldos(
    DateOnly Ate,
    IReadOnlyList<SaldoConta> Contas,
    IReadOnlyList<TotalMoeda> Totais,
    TotalConsolidado? Consolidado);
