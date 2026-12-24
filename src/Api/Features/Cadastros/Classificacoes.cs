using Api.Infra.Seguranca;
using Dados;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Fiscal;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Cadastros;

public sealed record DadosCategoria(
    string Nome,
    TipoCategoria Tipo,
    Guid? PaiId = null,
    bool Arquivada = false,
    Guid? Id = null,
    ClasseCarneLeao? CarneLeao = null) : IDadosCadastro;

public sealed record CategoriaResumo(
    Guid Id,
    long Rev,
    string Nome,
    TipoCategoria Tipo,
    Guid? PaiId,
    bool Arquivada,
    ClasseCarneLeao? CarneLeao) : IResumoCadastro;

public sealed record DadosCentro(string Nome, TipoCentro Tipo, bool Arquivada = false, Guid? Id = null) : IDadosCadastro;

public sealed record CentroResumo(Guid Id, long Rev, string Nome, TipoCentro Tipo, bool Arquivada) : IResumoCadastro;

public sealed record DadosProjeto(
    string Nome,
    DateOnly? Inicio = null,
    DateOnly? Fim = null,
    bool Arquivada = false,
    Guid? Id = null) : IDadosCadastro;

public sealed record ProjetoResumo(Guid Id, long Rev, string Nome, DateOnly? Inicio, DateOnly? Fim, bool Arquivada)
    : IResumoCadastro;

public sealed record DadosTag(string Nome, bool Arquivada = false, Guid? Id = null) : IDadosCadastro;

public sealed record TagResumo(Guid Id, long Rev, string Nome, bool Arquivada) : IResumoCadastro;

public sealed class ServicoCategorias(FinancasContexto contexto, SessaoAtual sessao)
    : ServicoCadastroMesclavel<Categoria, DadosCategoria, CategoriaResumo>(contexto, sessao)
{
    public override CategoriaResumo Resumir(Categoria entidade) =>
        new(entidade.Id, entidade.Rev, entidade.Nome, entidade.Tipo, entidade.PaiId, entidade.Arquivada, entidade.CarneLeao);

    public Task<Dictionary<Guid, Guid?>> PaisAsync(CancellationToken cancelamento) =>
        Contexto.Categorias.ToDictionaryAsync(c => c.Id, c => c.PaiId, cancelamento);

    protected override async Task PreencherAsync(Categoria entidade, DadosCategoria dados, CancellationToken cancelamento)
    {
        if (dados.Tipo != entidade.Tipo && await EmUsoAsync(entidade.Id, cancelamento))
        {
            throw ErroAplicacao.Conflito("tipo_em_uso", "O tipo não pode mudar em uma categoria em uso");
        }

        if (dados.PaiId is { } paiId)
        {
            if (!await Contexto.Categorias.AnyAsync(c => c.Id == paiId && c.Tipo == dados.Tipo, cancelamento))
            {
                throw ErroAplicacao.Invalido("referencia_invalida", "Escolha uma categoria superior do mesmo tipo");
            }

            Categoria.ExigirSemCiclo(entidade.Id, paiId, await PaisAsync(cancelamento));
        }

        entidade.Tipo = dados.Tipo;
        entidade.PaiId = dados.PaiId;
        entidade.Classificar(dados.CarneLeao);
    }

    protected override async Task<bool> EmUsoAsync(Guid id, CancellationToken cancelamento) =>
        await base.EmUsoAsync(id, cancelamento) || await Contexto.Categorias.AnyAsync(c => c.PaiId == id, cancelamento);

    protected override IQueryable<Lancamento> UsadosPor(Guid id) =>
        Contexto.Lancamentos.Where(l => l.Itens.Any(i => i.CategoriaId == id));

    protected override void Trocar(Lancamento lancamento, Guid origem, Guid destino)
    {
        foreach (var item in lancamento.Itens.Where(i => i.CategoriaId == origem))
        {
            item.CategoriaId = destino;
        }
    }

    protected override async Task MoverAsync(Categoria origem, Categoria destino, CancellationToken cancelamento)
    {
        if (origem.Tipo != destino.Tipo)
        {
            throw ErroAplicacao.Invalido("destino_invalido", "Escolha uma categoria do mesmo tipo");
        }

        Categoria.ExigirSemCiclo(origem.Id, destino.PaiId, await PaisAsync(cancelamento));
        foreach (var filha in await Contexto.Categorias.Where(c => c.PaiId == origem.Id).ToListAsync(cancelamento))
        {
            filha.PaiId = destino.Id;
        }
    }
}

public sealed class ServicoCentros(FinancasContexto contexto, SessaoAtual sessao)
    : ServicoCadastroMesclavel<Centro, DadosCentro, CentroResumo>(contexto, sessao)
{
    public override CentroResumo Resumir(Centro entidade) =>
        new(entidade.Id, entidade.Rev, entidade.Nome, entidade.Tipo, entidade.Arquivada);

    protected override Task PreencherAsync(Centro entidade, DadosCentro dados, CancellationToken cancelamento)
    {
        entidade.Tipo = dados.Tipo;
        return Task.CompletedTask;
    }

    protected override IQueryable<Lancamento> UsadosPor(Guid id) =>
        Contexto.Lancamentos.Where(l => l.Itens.Any(i => i.CentroId == id));

    protected override void Trocar(Lancamento lancamento, Guid origem, Guid destino)
    {
        foreach (var item in lancamento.Itens.Where(i => i.CentroId == origem))
        {
            item.CentroId = destino;
        }
    }
}

public sealed class ServicoProjetos(FinancasContexto contexto, SessaoAtual sessao)
    : ServicoCadastroMesclavel<Projeto, DadosProjeto, ProjetoResumo>(contexto, sessao)
{
    public override ProjetoResumo Resumir(Projeto entidade) =>
        new(entidade.Id, entidade.Rev, entidade.Nome, entidade.Inicio, entidade.Fim, entidade.Arquivada);

    protected override Task PreencherAsync(Projeto entidade, DadosProjeto dados, CancellationToken cancelamento)
    {
        Projeto.ValidarPeriodo(dados.Inicio, dados.Fim);
        entidade.Inicio = dados.Inicio;
        entidade.Fim = dados.Fim;
        return Task.CompletedTask;
    }

    protected override IQueryable<Lancamento> UsadosPor(Guid id) =>
        Contexto.Lancamentos.Where(l => l.Itens.Any(i => i.ProjetoId == id));

    protected override void Trocar(Lancamento lancamento, Guid origem, Guid destino)
    {
        foreach (var item in lancamento.Itens.Where(i => i.ProjetoId == origem))
        {
            item.ProjetoId = destino;
        }
    }
}

public sealed class ServicoTags(FinancasContexto contexto, SessaoAtual sessao)
    : ServicoCadastroMesclavel<Tag, DadosTag, TagResumo>(contexto, sessao)
{
    protected override int TamanhoNome => Tag.TamanhoNome;

    public override TagResumo Resumir(Tag entidade) => new(entidade.Id, entidade.Rev, entidade.Nome, entidade.Arquivada);

    protected override Task PreencherAsync(Tag entidade, DadosTag dados, CancellationToken cancelamento) => Task.CompletedTask;

    protected override IQueryable<Lancamento> UsadosPor(Guid id) =>
        Contexto.Lancamentos.Where(l => l.Tags.Any(t => t.TagId == id));

    protected override void Trocar(Lancamento lancamento, Guid origem, Guid destino)
    {
        Contexto.RemoveRange(lancamento.Tags.Where(t => t.TagId == origem).ToList());
        if (lancamento.Tags.All(t => t.TagId != destino))
        {
            Contexto.Add(new LancamentoTag
            {
                TenantId = lancamento.TenantId,
                Id = Guid.CreateVersion7(),
                LancamentoId = lancamento.Id,
                TagId = destino,
            });
        }
    }
}
