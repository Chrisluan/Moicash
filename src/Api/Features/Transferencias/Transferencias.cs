using Api.Features.Cadastros;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Transferencias;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Transferencias;

public sealed record DadosTransferencia(
    string Nome,
    Guid ContaOrigemId,
    Guid ContaDestinoId,
    TipoTransferencia Tipo,
    int? PercentualCentesimos = null,
    long? ValorCentavos = null,
    bool Arquivada = false,
    Guid? Id = null) : IDadosCadastro;

public sealed record TransferenciaResumo(
    Guid Id,
    long Rev,
    string Nome,
    Guid ContaOrigemId,
    Guid ContaDestinoId,
    TipoTransferencia Tipo,
    int? PercentualCentesimos,
    long? ValorCentavos,
    bool Arquivada) : IResumoCadastro;

public sealed class ServicoTransferencias(FinancasContexto contexto, SessaoAtual sessao)
    : ServicoCadastro<TransferenciaProgramada, DadosTransferencia, TransferenciaResumo>(contexto, sessao)
{
    public override TransferenciaResumo Resumir(TransferenciaProgramada entidade) => new(
        entidade.Id,
        entidade.Rev,
        entidade.Nome,
        entidade.ContaOrigemId,
        entidade.ContaDestinoId,
        entidade.Tipo,
        entidade.PercentualCentesimos,
        entidade.ValorCentavos,
        entidade.Arquivada);

    public IQueryable<TransferenciaProgramada> Permitidas() => Sessao.ContasLegiveis() is { } ids
        ? Contexto.Transferencias.Where(t => ids.Contains(t.ContaOrigemId) && ids.Contains(t.ContaDestinoId))
        : Contexto.Transferencias;

    protected override IQueryable<TransferenciaProgramada> Visiveis() => Permitidas();

    protected override void ExigirAcesso(TransferenciaProgramada entidade)
    {
        Sessao.ExigirEscritaNaConta(entidade.ContaOrigemId);
        Sessao.ExigirEscritaNaConta(entidade.ContaDestinoId);
    }

    protected override Task<bool> EmUsoAsync(Guid id, CancellationToken cancelamento) => Task.FromResult(false);

    protected override async Task PreencherAsync(
        TransferenciaProgramada entidade,
        DadosTransferencia dados,
        CancellationToken cancelamento)
    {
        entidade.Definir(dados.ContaOrigemId, dados.ContaDestinoId, dados.Tipo, dados.PercentualCentesimos, dados.ValorCentavos);
        var contas = await Contexto.Contas.AsNoTracking()
            .Where(c => c.Id == entidade.ContaOrigemId || c.Id == entidade.ContaDestinoId)
            .ToListAsync(cancelamento);
        if (contas.Count != 2 || contas.Exists(c => !Sessao.PodeLerConta(c.Id)))
        {
            throw ErroAplicacao.Invalido("referencia_invalida", "Um dos cadastros informados não existe neste espaço");
        }

        ExigirAcesso(entidade);
        if (contas.Exists(c => c.Tipo == TipoConta.Cartao))
        {
            throw ErroAplicacao.Invalido("conta_de_cartao", "Use contas que não sejam cartão de crédito");
        }

        if (contas[0].Moeda != contas[1].Moeda)
        {
            throw ErroAplicacao.Invalido("moedas_diferentes", "As duas contas precisam ter a mesma moeda");
        }

        if (!entidade.Arquivada && contas.Exists(c => c.Arquivada))
        {
            throw ErroAplicacao.Conflito("conta_arquivada", "Esta conta está arquivada");
        }
    }
}
