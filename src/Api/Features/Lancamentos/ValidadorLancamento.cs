using Api.Infra.Seguranca;
using Dados;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Lancamentos;

public sealed class ValidadorLancamento(FinancasContexto contexto, SessaoAtual sessao)
{
    private static readonly DateOnly PrimeiraData = new(1900, 1, 1);
    private static readonly DateOnly UltimaData = new(2200, 12, 31);

    public static void ExigirDatas(params DateOnly?[] datas)
    {
        if (datas.Any(d => d < PrimeiraData || d > UltimaData))
        {
            throw ErroAplicacao.Invalido("data_invalida", "Informe uma data válida");
        }
    }

    public async Task<ModeloLancamento> ValidarAsync(
        ModeloLancamento informado,
        Lancamento? atual,
        CancellationToken cancelamento)
    {
        var modelo = informado.Validar();
        var moedas = await ValidarContasAsync(modelo, atual, cancelamento);
        await ValidarCategoriasAsync(modelo, cancelamento);
        await ExigirTodosAsync(contexto.Centros, modelo.Itens.Select(i => i.CentroId), cancelamento);
        await ExigirTodosAsync(contexto.Projetos, modelo.Itens.Select(i => i.ProjetoId), cancelamento);
        await ExigirTodosAsync(contexto.Contatos, [modelo.ContatoId], cancelamento);
        await ExigirTodosAsync(contexto.Tags, modelo.TagIds.Select(t => (Guid?)t), cancelamento);
        return modelo.ComDestinos(moedas);
    }

    public void ExigirEscrita(Lancamento lancamento)
    {
        foreach (var contaId in ContasDe(lancamento.ComoModelo()))
        {
            sessao.ExigirEscritaNaConta(contaId);
        }
    }

    private static List<Guid> ContasDe(ModeloLancamento modelo) =>
        modelo.Itens.Select(i => i.ContaDestinoId).OfType<Guid>().Append(modelo.ContaId).Distinct().ToList();

    private static ErroAplicacao ReferenciaInvalida() =>
        ErroAplicacao.Invalido("referencia_invalida", "Um dos cadastros informados não existe neste espaço");

    private static async Task ExigirTodosAsync<T>(IQueryable<T> cadastros, IEnumerable<Guid?> referencias, CancellationToken cancelamento)
        where T : Cadastro
    {
        var ids = referencias.OfType<Guid>().Distinct().ToList();
        if (ids.Count > 0 && await cadastros.CountAsync(c => ids.Contains(c.Id), cancelamento) != ids.Count)
        {
            throw ReferenciaInvalida();
        }
    }

    private async Task<Dictionary<Guid, string>> ValidarContasAsync(
        ModeloLancamento modelo,
        Lancamento? atual,
        CancellationToken cancelamento)
    {
        var ids = ContasDe(modelo);
        var contas = await contexto.Contas.AsNoTracking().Where(c => ids.Contains(c.Id)).ToListAsync(cancelamento);
        if (contas.Count != ids.Count || contas.Any(c => !sessao.PodeLerConta(c.Id)))
        {
            throw ReferenciaInvalida();
        }

        contas.ForEach(c => sessao.ExigirEscritaNaConta(c.Id));
        if (contas.Count(c => c.Tipo == TipoConta.Cartao) > 1)
        {
            throw ErroAplicacao.Invalido("cartoes_demais", "Use somente um cartão por lançamento");
        }

        var usadas = atual is null ? [] : ContasDe(atual.ComoModelo());
        if (contas.Any(c => c.Arquivada && !usadas.Contains(c.Id)))
        {
            throw ErroAplicacao.Conflito("conta_arquivada", "Esta conta está arquivada");
        }

        return contas.ToDictionary(c => c.Id, c => c.Moeda);
    }

    private async Task ValidarCategoriasAsync(ModeloLancamento modelo, CancellationToken cancelamento)
    {
        var ids = modelo.Itens.Select(i => i.CategoriaId).OfType<Guid>().Distinct().ToList();
        if (ids.Count == 0)
        {
            return;
        }

        var tipos = await contexto.Categorias.Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Tipo, cancelamento);
        if (tipos.Count != ids.Count)
        {
            throw ReferenciaInvalida();
        }

        if (modelo.Itens.Any(i => i.CategoriaId is { } id
            && tipos[id] != (i.Tipo == TipoItem.Receita ? TipoCategoria.Receita : TipoCategoria.Despesa)))
        {
            throw ErroAplicacao.Invalido("categoria_incompativel", "A categoria não combina com o tipo do item");
        }
    }
}
