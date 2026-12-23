using System.Text.Json;
using Api.Features.Cadastros;
using Api.Features.Cartoes;
using Api.Features.Lancamentos;
using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Cartoes;
using Dominio.Comum;
using Dominio.Lancamentos;
using Dominio.Transferencias;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Api.Features.Sincronizacao;

public interface IEntidadeSync
{
    string Nome { get; }

    bool PodeLer { get; }

    Task<List<Mudanca>> MudancasAsync(long desde, int quantidade, CancellationToken cancelamento);

    Task<object?> AplicarAsync(OperacaoSync operacao, CancellationToken cancelamento);

    Task<Mudanca?> AtualAsync(Guid id, CancellationToken cancelamento);
}

public abstract class EntidadeSync<T>(FinancasContexto contexto, string nome) : IEntidadeSync
    where T : EntidadeTenant
{
    public string Nome => nome;

    public abstract bool PodeLer { get; }

    public async Task<List<Mudanca>> MudancasAsync(long desde, int quantidade, CancellationToken cancelamento)
    {
        await PrepararAsync(cancelamento);
        var registros = await ComExcluidos()
            .Where(e => e.Rev > desde)
            .OrderBy(e => e.Rev)
            .Take(quantidade)
            .ToListAsync(cancelamento);
        return registros.ConvertAll(ComoMudanca);
    }

    public async Task<Mudanca?> AtualAsync(Guid id, CancellationToken cancelamento)
    {
        await PrepararAsync(cancelamento);
        var registro = await ComExcluidos().SingleOrDefaultAsync(e => e.Id == id, cancelamento);
        return registro is not null && Visivel(registro) ? ComoMudanca(registro) : null;
    }

    public abstract Task<object?> AplicarAsync(OperacaoSync operacao, CancellationToken cancelamento);

    protected abstract object Projetar(T entidade);

    protected virtual Task PrepararAsync(CancellationToken cancelamento) => Task.CompletedTask;

    protected virtual IQueryable<T> Completar(IQueryable<T> consulta) => consulta;

    protected virtual bool Visivel(T entidade) => true;

    private Mudanca ComoMudanca(T entidade) =>
        new(nome, entidade.Id, entidade.Rev, entidade.ExcluidoEm is null && Visivel(entidade) ? Projetar(entidade) : null);

    private IQueryable<T> ComExcluidos() =>
        Completar(contexto.Set<T>()).IgnoreQueryFilters([Filtros.Excluidos]).AsNoTracking();
}

public abstract class EntidadeSyncGravavel<T, TDados>(FinancasContexto contexto, string nome, IOptions<JsonOptions> json)
    : EntidadeSync<T>(contexto, nome)
    where T : EntidadeTenant
{
    public override async Task<object?> AplicarAsync(OperacaoSync operacao, CancellationToken cancelamento)
    {
        switch (operacao.Acao)
        {
            case AcaoSync.Criar:
                return await CriarAsync(operacao.Id, Ler<TDados>(operacao), cancelamento);
            case AcaoSync.Editar:
                return await AlterarAsync(operacao.Id, LerRev(operacao), Ler<TDados>(operacao), cancelamento);
            default:
                await ExcluirAsync(operacao, LerRev(operacao), cancelamento);
                return null;
        }
    }

    protected abstract Task<object> CriarAsync(Guid id, TDados dados, CancellationToken cancelamento);

    protected abstract Task<object> AlterarAsync(Guid id, long rev, TDados dados, CancellationToken cancelamento);

    protected abstract Task ExcluirAsync(OperacaoSync operacao, long rev, CancellationToken cancelamento);

    protected TLido Ler<TLido>(OperacaoSync operacao)
    {
        try
        {
            return operacao.Dados is { } dados && dados.Deserialize<TLido>(json.Value.SerializerOptions) is { } lido
                ? lido
                : throw DadosInvalidos();
        }
        catch (JsonException)
        {
            throw DadosInvalidos();
        }
    }

    private static long LerRev(OperacaoSync operacao) =>
        operacao.RevBase ?? throw ErroAplicacao.Invalido("rev_ausente", "Informe revBase");

    private static ErroAplicacao DadosInvalidos() => ErroAplicacao.Invalido("dados_invalidos", "Dados inválidos");
}

public sealed class CadastroSync<TServico, T, TDados, TResumo>(
    FinancasContexto contexto,
    SessaoAtual sessao,
    TServico servico,
    IOptions<JsonOptions> json) : EntidadeSyncGravavel<T, TDados>(contexto, typeof(T).Name.ToLowerInvariant(), json)
    where TServico : ServicoCadastro<T, TDados, TResumo>
    where T : Cadastro, new()
    where TDados : IDadosCadastro
    where TResumo : IResumoCadastro
{
    public override bool PodeLer => servico.PodeLer;

    protected override bool Visivel(T entidade) => entidade switch
    {
        Conta conta => sessao.PodeLerConta(conta.Id),
        TransferenciaProgramada regra => sessao.PodeLerConta(regra.ContaOrigemId) && sessao.PodeLerConta(regra.ContaDestinoId),
        _ => true,
    };

    protected override object Projetar(T entidade) => servico.Resumir(entidade);

    protected override async Task<object> CriarAsync(Guid id, TDados dados, CancellationToken cancelamento) =>
        await servico.CriarAsync(id, dados, cancelamento);

    protected override async Task<object> AlterarAsync(Guid id, long rev, TDados dados, CancellationToken cancelamento) =>
        await servico.AlterarAsync(id, rev, dados, cancelamento);

    protected override Task ExcluirAsync(OperacaoSync operacao, long rev, CancellationToken cancelamento) =>
        servico.ExcluirAsync(operacao.Id, rev, cancelamento);
}

public sealed class LancamentoSync(
    FinancasContexto contexto,
    SessaoAtual sessao,
    CalendarioTenant calendario,
    ServicoLancamentos servico,
    IOptions<JsonOptions> json) : EntidadeSyncGravavel<Lancamento, DadosLancamento>(contexto, "lancamento", json)
{
    private DateOnly hoje;

    public override bool PodeLer => sessao.Nivel(Modulo.Lancamentos) >= NivelAcesso.Leitura;

    protected override async Task PrepararAsync(CancellationToken cancelamento) => hoje = await calendario.HojeAsync(cancelamento);

    protected override IQueryable<Lancamento> Completar(IQueryable<Lancamento> consulta) =>
        consulta.Include(l => l.Itens).Include(l => l.Tags).Include(l => l.Recorrencia).Include(l => l.Fatura).Include(l => l.Anexos).AsSplitQuery();

    protected override bool Visivel(Lancamento entidade) => sessao.PodeLerConta(entidade.ContaId);

    protected override object Projetar(Lancamento entidade) => LancamentoResumo.De(entidade, hoje);

    protected override async Task<object> CriarAsync(Guid id, DadosLancamento dados, CancellationToken cancelamento) =>
        await servico.CriarAsync(dados with { Id = id }, cancelamento);

    protected override async Task<object> AlterarAsync(
        Guid id,
        long rev,
        DadosLancamento dados,
        CancellationToken cancelamento) =>
        await servico.AlterarAsync(id, rev, dados, cancelamento);

    protected override Task ExcluirAsync(OperacaoSync operacao, long rev, CancellationToken cancelamento) =>
        servico.ExcluirAsync(
            operacao.Id,
            rev,
            operacao.Dados is null ? EscopoSerie.Este : Ler<DadosExclusao>(operacao).Escopo,
            cancelamento);
}

public abstract class EntidadeSyncLeitura<T>(FinancasContexto contexto, string nome) : EntidadeSync<T>(contexto, nome)
    where T : EntidadeTenant
{
    public override Task<object?> AplicarAsync(OperacaoSync operacao, CancellationToken cancelamento) =>
        throw ErroAplicacao.Invalido("somente_leitura", "Este cadastro só pode ser alterado com conexão");
}

public sealed class CartaoSync(FinancasContexto contexto, SessaoAtual sessao, ServicoCartoes servico)
    : EntidadeSyncLeitura<Cartao>(contexto, "cartao")
{
    public override bool PodeLer => servico.PodeLer;

    protected override IQueryable<Cartao> Completar(IQueryable<Cartao> consulta) => consulta.Include(c => c.Conta);

    protected override bool Visivel(Cartao entidade) => sessao.PodeLerConta(entidade.Id);

    protected override object Projetar(Cartao entidade) => CartaoResumo.De(entidade, null);
}

public sealed class FaturaSync(FinancasContexto contexto, SessaoAtual sessao) : EntidadeSyncLeitura<Fatura>(contexto, "fatura")
{
    public override bool PodeLer => sessao.Nivel(Modulo.Lancamentos) >= NivelAcesso.Leitura;

    protected override bool Visivel(Fatura entidade) => sessao.PodeLerConta(entidade.ContaId);

    protected override object Projetar(Fatura entidade) => new
    {
        entidade.Id,
        entidade.Rev,
        CartaoId = entidade.ContaId,
        entidade.Competencia,
        entidade.Fechamento,
        entidade.Vencimento,
        entidade.Estado,
        entidade.TotalCentavos,
    };
}

public sealed class MembroSync(FinancasContexto contexto, SessaoAtual sessao) : EntidadeSyncLeitura<Membro>(contexto, "membro")
{
    public override bool PodeLer => Permissoes.Administra(sessao.Membro.Papel);

    protected override object Projetar(Membro entidade) => new { entidade.Id, entidade.Rev, entidade.UsuarioId, entidade.Papel };
}
