using Api.Features.Cadastros;
using Api.Features.Importacoes;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Lancamentos;
using Dominio.Regras;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Regras;

public sealed record DadosRegra(
    string Nome,
    Guid? CategoriaId = null,
    Guid? CentroId = null,
    Guid? ProjetoId = null,
    Guid? ContatoId = null,
    bool Arquivada = false,
    Guid? Id = null) : IDadosCadastro;

public sealed record RegraResumo(
    Guid Id,
    long Rev,
    string Nome,
    Guid? CategoriaId,
    Guid? CentroId,
    Guid? ProjetoId,
    Guid? ContatoId,
    bool Arquivada) : IResumoCadastro;

public sealed class ServicoRegras(FinancasContexto contexto, SessaoAtual sessao)
    : ServicoCadastro<RegraClassificacao, DadosRegra, RegraResumo>(contexto, sessao)
{
    public override RegraResumo Resumir(RegraClassificacao entidade) => new(
        entidade.Id,
        entidade.Rev,
        entidade.Nome,
        entidade.CategoriaId,
        entidade.CentroId,
        entidade.ProjetoId,
        entidade.ContatoId,
        entidade.Arquivada);

    public async Task<Classificador> ClassificadorAsync(CancellationToken cancelamento) => new(
        await Contexto.Regras.AsNoTracking().Where(r => !r.Arquivada).ToListAsync(cancelamento),
        await Contexto.Categorias.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Tipo, cancelamento));

    protected override Task<bool> EmUsoAsync(Guid id, CancellationToken cancelamento) => Task.FromResult(false);

    protected override async Task PreencherAsync(RegraClassificacao entidade, DadosRegra dados, CancellationToken cancelamento)
    {
        if (Valores.Normalizar(entidade.Nome).Length == 0)
        {
            throw ErroAplicacao.Invalido("nome_invalido", "Informe um texto com letras ou números");
        }

        entidade.Definir(dados.CategoriaId, dados.CentroId, dados.ProjetoId, dados.ContatoId);
        await ExigirAsync(Contexto.Categorias, dados.CategoriaId, cancelamento);
        await ExigirAsync(Contexto.Centros, dados.CentroId, cancelamento);
        await ExigirAsync(Contexto.Projetos, dados.ProjetoId, cancelamento);
        await ExigirAsync(Contexto.Contatos, dados.ContatoId, cancelamento);
    }

    private static async Task ExigirAsync<T>(IQueryable<T> cadastros, Guid? id, CancellationToken cancelamento)
        where T : Cadastro
    {
        if (id is { } informado && !await cadastros.AnyAsync(c => c.Id == informado, cancelamento))
        {
            throw ErroAplicacao.Invalido("referencia_invalida", "Um dos cadastros informados não existe neste espaço");
        }
    }
}

public sealed class Classificador(IEnumerable<RegraClassificacao> regras, Dictionary<Guid, TipoCategoria> tipos)
{
    private readonly List<(string Texto, RegraClassificacao Regra)> ordenadas = regras
        .Select(r => (Texto: Valores.Normalizar(r.Nome), Regra: r))
        .OrderByDescending(r => r.Texto.Length)
        .ThenBy(r => r.Regra.Id)
        .ToList();

    public LinhaImportar Classificar(LinhaImportar linha)
    {
        if (linha.Itens is not [{ Tipo: not TipoItem.Transferencia } item])
        {
            return linha;
        }

        var descricao = Valores.Normalizar(linha.Descricao);
        var tipo = item.Tipo == TipoItem.Receita ? TipoCategoria.Receita : TipoCategoria.Despesa;
        var regra = ordenadas.Find(r => descricao.Contains(r.Texto, StringComparison.Ordinal) && Combina(r.Regra, tipo)).Regra;
        return regra is null
            ? linha
            : linha with
            {
                ContatoId = linha.ContatoId ?? regra.ContatoId,
                Itens =
                [
                    item with
                    {
                        CategoriaId = item.CategoriaId ?? regra.CategoriaId,
                        CentroId = item.CentroId ?? regra.CentroId,
                        ProjetoId = item.ProjetoId ?? regra.ProjetoId,
                    },
                ],
            };
    }

    private bool Combina(RegraClassificacao regra, TipoCategoria tipo) =>
        regra.CategoriaId is not { } id || tipos.GetValueOrDefault(id) == tipo;
}
