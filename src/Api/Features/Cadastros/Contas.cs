using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Cadastros;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Cadastros;

public sealed record DadosConta(
    string Nome,
    TipoConta Tipo,
    long SaldoInicialCentavos = 0,
    DateOnly? SaldoInicialData = null,
    string Moeda = Conta.MoedaPadrao,
    bool IncluirNoTotal = true,
    bool Arquivada = false,
    Guid? Id = null) : IDadosCadastro;

public sealed record ContaResumo(
    Guid Id,
    long Rev,
    string Nome,
    TipoConta Tipo,
    string Moeda,
    long SaldoInicialCentavos,
    DateOnly SaldoInicialData,
    bool IncluirNoTotal,
    bool Arquivada) : IResumoCadastro;

public sealed class ServicoContas(FinancasContexto contexto, SessaoAtual sessao, CalendarioTenant calendario)
    : ServicoCadastro<Conta, DadosConta, ContaResumo>(contexto, sessao)
{
    private const long SaldoMaximo = 10_000_000_000_000;

    public override ContaResumo Resumir(Conta entidade) => new(
        entidade.Id,
        entidade.Rev,
        entidade.Nome,
        entidade.Tipo,
        entidade.Moeda,
        entidade.SaldoInicialCentavos,
        entidade.SaldoInicialData,
        entidade.IncluirNoTotal,
        entidade.Arquivada);

    protected override IQueryable<Conta> Visiveis() =>
        Sessao.ContasLegiveis() is { } ids ? Contexto.Contas.Where(c => ids.Contains(c.Id)) : Contexto.Contas;

    protected override void ExigirAcesso(Conta entidade)
    {
        Sessao.ExigirEscritaNaConta(entidade.Id);
        if (entidade.Tipo == TipoConta.Cartao)
        {
            throw ErroAplicacao.Conflito("conta_de_cartao", "Altere esta conta em Cartões");
        }
    }

    protected override Task ExigirCriacaoAsync(CancellationToken cancelamento) =>
        Sessao.Membro.Contas is null ? Task.CompletedTask : throw ErroAplicacao.SemPermissao();

    protected override async Task PreencherAsync(Conta entidade, DadosConta dados, CancellationToken cancelamento)
    {
        if (dados.Tipo == TipoConta.Cartao)
        {
            throw ErroAplicacao.Invalido("conta_de_cartao", "Cadastre o cartão em Cartões");
        }

        if (dados.SaldoInicialCentavos is < -SaldoMaximo or > SaldoMaximo)
        {
            throw ErroAplicacao.Invalido("valor_invalido", "Informe um saldo inicial válido");
        }

        var moeda = Conta.ValidarMoeda(dados.Moeda);
        if (moeda != entidade.Moeda && await EmUsoAsync(entidade.Id, cancelamento))
        {
            throw ErroAplicacao.Conflito("moeda_em_uso", "A moeda não pode mudar depois do primeiro lançamento");
        }

        entidade.Tipo = dados.Tipo;
        entidade.Moeda = moeda;
        entidade.SaldoInicialCentavos = dados.SaldoInicialCentavos;
        if (dados.SaldoInicialData is not null || entidade.SaldoInicialData == default)
        {
            entidade.SaldoInicialData = dados.SaldoInicialData ?? await calendario.HojeAsync(cancelamento);
        }

        entidade.IncluirNoTotal = dados.IncluirNoTotal;
    }

    protected override async Task<bool> EmUsoAsync(Guid id, CancellationToken cancelamento) =>
        await Contexto.Lancamentos.AnyAsync(l => l.ContaId == id, cancelamento)
        || await Contexto.LancamentoItens.AnyAsync(i => i.ContaDestinoId == id, cancelamento)
        || await Contexto.Cartoes.AnyAsync(c => c.ContaPagamentoId == id, cancelamento)
        || await Contexto.Transferencias.AnyAsync(t => t.ContaOrigemId == id || t.ContaDestinoId == id, cancelamento);
}
