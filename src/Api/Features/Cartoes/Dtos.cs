using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Dominio.Cadastros;
using Dominio.Cartoes;

namespace Api.Features.Cartoes;

public sealed record DadosCartao(
    string Nome,
    int DiaVencimento,
    int DiasFechamento,
    TipoLimite TipoLimite = TipoLimite.Total,
    long? LimiteCentavos = null,
    Guid? ContaPagamentoId = null,
    string? Titular = null,
    IReadOnlyList<string>? Adicionais = null,
    DateOnly? PrimeiraFatura = null,
    long SaldoAnteriorCentavos = 0,
    string Moeda = Conta.MoedaPadrao,
    bool IncluirNoTotal = true,
    bool Arquivada = false,
    Guid? Id = null);

public sealed record FaturaResumo(
    Guid? Id,
    Guid CartaoId,
    DateOnly Competencia,
    DateOnly Fechamento,
    DateOnly Vencimento,
    EstadoFatura Estado,
    long SaldoAnteriorCentavos,
    long LancadoCentavos,
    long TotalCentavos,
    long PagoCentavos,
    long AgendadoCentavos,
    long RestanteCentavos,
    bool PodeFechar,
    bool PodeReabrir)
{
    public static List<FaturaResumo> Listar(Guid cartaoId, List<PosicaoFatura> quadro, DateOnly atual)
    {
        var fechadas = quadro.Count(f => f.Estado == EstadoFatura.Fechada);
        return quadro.Select((f, i) => new FaturaResumo(
            f.FaturaId,
            cartaoId,
            f.Competencia,
            f.Fechamento,
            f.Vencimento,
            f.Estado,
            f.SaldoAnteriorCentavos,
            f.Soma.LancadoCentavos,
            f.TotalCentavos,
            f.Soma.PagoCentavos,
            f.Soma.AgendadoCentavos,
            f.RestanteCentavos,
            i == fechadas && f.Competencia <= atual,
            i == fechadas - 1)).ToList();
    }
}

public sealed record SituacaoCartao(long EmAbertoCentavos, long? DisponivelCentavos, FaturaResumo FaturaAtual);

public sealed record CartaoResumo(
    Guid Id,
    long Rev,
    string Nome,
    string Moeda,
    bool IncluirNoTotal,
    bool Arquivada,
    TipoLimite TipoLimite,
    long? LimiteCentavos,
    int DiaVencimento,
    int DiasFechamento,
    Guid? ContaPagamentoId,
    string? Titular,
    IReadOnlyList<string> Adicionais,
    DateOnly PrimeiraFatura,
    long SaldoAnteriorCentavos,
    SituacaoCartao? Situacao)
{
    public static CartaoResumo De(Cartao cartao, SituacaoCartao? situacao) => new(
        cartao.Id,
        cartao.Rev,
        cartao.Conta.Nome,
        cartao.Conta.Moeda,
        cartao.Conta.IncluirNoTotal,
        cartao.Conta.Arquivada,
        cartao.TipoLimite,
        cartao.LimiteCentavos,
        cartao.DiaVencimento,
        cartao.DiasFechamento,
        cartao.ContaPagamentoId,
        cartao.Titular,
        cartao.Adicionais,
        cartao.PrimeiraFatura,
        -cartao.Conta.SaldoInicialCentavos,
        situacao);
}

public sealed record ConsultaFaturas(DateOnly? De, [property: Range(1, 60)][property: DefaultValue(12)] int Limite = 12);

public sealed record ConsultaPeriodo(DateOnly De, DateOnly Ate);

public sealed record PaginaFaturas(IReadOnlyList<FaturaResumo> Itens, DateOnly? Proximo);

public sealed record DadosFechamento(long ValorCentavos, bool AgendarPagamento = false);
