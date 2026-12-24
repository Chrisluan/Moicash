using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Lancamentos;
using Dominio.Metas;
using Dominio.Regras;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Cadastros;

public interface IDadosCadastro
{
    Guid? Id { get; }

    string Nome { get; }

    bool Arquivada { get; }
}

public interface IResumoCadastro
{
    Guid Id { get; }
}

public sealed record DadosMesclagem(Guid DestinoId);

public abstract class ServicoCadastro<T, TDados, TResumo>(FinancasContexto contexto, SessaoAtual sessao)
    where T : Cadastro, new()
    where TDados : IDadosCadastro
    where TResumo : IResumoCadastro
{
    public virtual bool PodeLer =>
        sessao.Nivel(Modulo.Cadastros) >= NivelAcesso.Leitura || sessao.Nivel(Modulo.Lancamentos) >= NivelAcesso.Leitura;

    protected FinancasContexto Contexto => contexto;

    protected SessaoAtual Sessao => sessao;

    protected virtual Modulo ModuloDono => Modulo.Cadastros;

    protected virtual int TamanhoNome => Cadastro.TamanhoNomePadrao;

    public abstract TResumo Resumir(T entidade);

    public async Task<Pagina<TResumo>> ListarAsync(Paginacao paginacao, CancellationToken cancelamento)
    {
        ExigirLeitura();
        var itens = await Visiveis()
            .AsNoTracking()
            .Where(c => paginacao.Cursor == null || c.Id > paginacao.Cursor)
            .OrderBy(c => c.Id)
            .Take(paginacao.Limite + 1)
            .ToListAsync(cancelamento);
        return Pagina.Montar(itens.ConvertAll(Resumir), paginacao.Limite, c => c.Id);
    }

    public async Task<TResumo> ObterAsync(Guid id, CancellationToken cancelamento)
    {
        ExigirLeitura();
        return Resumir(await BuscarAsync(id, cancelamento));
    }

    public Task<TResumo> CriarAsync(Guid? id, TDados dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var entidade = new T { Id = id is { } informado && informado != Guid.Empty ? informado : Guid.CreateVersion7() };
            await ExigirCriacaoAsync(cancelamento);
            await PreencherComumAsync(entidade, dados, cancelamento);
            contexto.Add(entidade);
            await contexto.SaveChangesAsync(cancelamento);
            return Resumir(entidade);
        },
        cancelamento);

    public Task<TResumo> AlterarAsync(Guid id, long rev, TDados dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var entidade = await BuscarParaAlterarAsync(id, rev, cancelamento);
            await PreencherComumAsync(entidade, dados, cancelamento);
            await contexto.SaveChangesAsync(cancelamento);
            return Resumir(entidade);
        },
        cancelamento);

    public Task ExcluirAsync(Guid id, long rev, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var entidade = await BuscarParaAlterarAsync(id, rev, cancelamento);
            if (await EmUsoAsync(id, cancelamento))
            {
                throw ErroAplicacao.Conflito("em_uso", "Este cadastro está em uso. Arquive ou mescle com outro");
            }

            contexto.Remove(entidade);
            return await contexto.SaveChangesAsync(cancelamento);
        },
        cancelamento);

    protected abstract Task PreencherAsync(T entidade, TDados dados, CancellationToken cancelamento);

    protected abstract Task<bool> EmUsoAsync(Guid id, CancellationToken cancelamento);

    protected virtual Task ExigirCriacaoAsync(CancellationToken cancelamento) => Task.CompletedTask;

    protected virtual void ExigirAcesso(T entidade)
    {
    }

    protected virtual IQueryable<T> Visiveis() => contexto.Set<T>();

    protected async Task<TRetorno> GravarAsync<TRetorno>(Func<Task<TRetorno>> acao, CancellationToken cancelamento)
    {
        sessao.Exigir(ModuloDono, NivelAcesso.Escrita);
        return await contexto.ComTravaAsync(sessao.Membro.TenantId, acao, cancelamento);
    }

    protected async Task<T> BuscarAsync(Guid id, CancellationToken cancelamento) =>
        await Visiveis().SingleOrDefaultAsync(c => c.Id == id, cancelamento) ?? throw ErroAplicacao.NaoEncontrado();

    protected async Task<T> BuscarParaAlterarAsync(Guid id, long rev, CancellationToken cancelamento)
    {
        var entidade = await BuscarAsync(id, cancelamento);
        ExigirAcesso(entidade);
        RevEsperada.Conferir(entidade, rev);
        return entidade;
    }

    private async Task PreencherComumAsync(T entidade, TDados dados, CancellationToken cancelamento)
    {
        entidade.Nome = Cadastro.ValidarNome(dados.Nome, TamanhoNome);
        entidade.Arquivada = dados.Arquivada;
        await PreencherAsync(entidade, dados, cancelamento);
    }

    private void ExigirLeitura()
    {
        if (!PodeLer)
        {
            throw ErroAplicacao.SemPermissao();
        }
    }
}

public abstract class ServicoCadastroMesclavel<T, TDados, TResumo>(FinancasContexto contexto, SessaoAtual sessao)
    : ServicoCadastro<T, TDados, TResumo>(contexto, sessao)
    where T : Cadastro, new()
    where TDados : IDadosCadastro
    where TResumo : IResumoCadastro
{
    public Task<TResumo> MesclarAsync(Guid id, long rev, Guid destinoId, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var origem = await BuscarParaAlterarAsync(id, rev, cancelamento);
            var destino = destinoId == id ? null : await Visiveis().SingleOrDefaultAsync(c => c.Id == destinoId, cancelamento);
            if (destino is null)
            {
                throw ErroAplicacao.Invalido("destino_invalido", "Escolha outro cadastro deste espaço");
            }

            await MoverAsync(origem, destino, cancelamento);
            foreach (var lancamento in await AfetadosAsync(id, cancelamento))
            {
                Trocar(lancamento, id, destinoId);
                Contexto.Tocar(lancamento);
            }

            foreach (var serie in await Contexto.Recorrencias.Where(r => r.Modelo != null).ToListAsync(cancelamento))
            {
                serie.Modelo = serie.Modelo!.Trocar(id, destinoId);
            }

            await MoverMetasAsync(id, destinoId, cancelamento);
            (await RegrasDe(id).ToListAsync(cancelamento)).ForEach(r => r.Trocar(id, destinoId));
            Contexto.Remove(origem);
            await Contexto.SaveChangesAsync(cancelamento);
            return Resumir(destino);
        },
        cancelamento);

    protected override async Task<bool> EmUsoAsync(Guid id, CancellationToken cancelamento) =>
        await UsadosPor(id).AnyAsync(cancelamento) || await MetasDe(id).AnyAsync(cancelamento) || await RegrasDe(id).AnyAsync(cancelamento);

    protected abstract IQueryable<Lancamento> UsadosPor(Guid id);

    protected abstract void Trocar(Lancamento lancamento, Guid origem, Guid destino);

    protected virtual Task MoverAsync(T origem, T destino, CancellationToken cancelamento) => Task.CompletedTask;

    private IQueryable<Meta> MetasDe(Guid id) =>
        Contexto.Metas.Where(m => m.CategoriaId == id || m.CentroId == id || m.ProjetoId == id);

    private IQueryable<RegraClassificacao> RegrasDe(Guid id) =>
        Contexto.Regras.Where(r => r.CategoriaId == id || r.CentroId == id || r.ProjetoId == id || r.ContatoId == id);

    private async Task MoverMetasAsync(Guid origem, Guid destino, CancellationToken cancelamento)
    {
        var movidas = await MetasDe(origem).ToListAsync(cancelamento);
        var existentes = await MetasDe(destino).ToListAsync(cancelamento);
        movidas.ForEach(m => m.Trocar(origem, destino));
        if (movidas.Exists(m => existentes.Exists(m.Sobrepoe)))
        {
            throw ErroAplicacao.Conflito("meta_sobreposta", "Os dois cadastros têm metas no mesmo período. Ajuste uma delas antes de mesclar");
        }
    }

    private Task<List<Lancamento>> AfetadosAsync(Guid id, CancellationToken cancelamento) =>
        UsadosPor(id).Include(l => l.Itens).Include(l => l.Tags).AsSplitQuery().ToListAsync(cancelamento);
}
