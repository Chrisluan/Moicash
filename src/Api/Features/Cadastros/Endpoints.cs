using Api.Infra.Web;
using Dominio.Cadastros;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Api.Features.Cadastros;

public static class Endpoints
{
    public static void MapearCadastros(this IEndpointRouteBuilder rotas)
    {
        rotas.MapearCadastro<ServicoContas, Conta, DadosConta, ContaResumo>("contas");
        rotas.MapearMesclavel<ServicoCategorias, Categoria, DadosCategoria, CategoriaResumo>("categorias");
        rotas.MapearMesclavel<ServicoCentros, Centro, DadosCentro, CentroResumo>("centros");
        rotas.MapearMesclavel<ServicoProjetos, Projeto, DadosProjeto, ProjetoResumo>("projetos");
        rotas.MapearMesclavel<ServicoContatos, Contato, DadosContato, ContatoResumo>("contatos");
        rotas.MapearMesclavel<ServicoTags, Tag, DadosTag, TagResumo>("tags");
    }

    private static RouteGroupBuilder MapearCadastro<TServico, T, TDados, TResumo>(this IEndpointRouteBuilder rotas, string recurso)
        where TServico : ServicoCadastro<T, TDados, TResumo>
        where T : Cadastro, new()
        where TDados : IDadosCadastro
        where TResumo : IResumoCadastro
    {
        Delegate listar = ListarAsync<TServico, T, TDados, TResumo>;
        Delegate obter = ObterAsync<TServico, T, TDados, TResumo>;
        Delegate criar = CriarAsync<TServico, T, TDados, TResumo>;
        Delegate alterar = AlterarAsync<TServico, T, TDados, TResumo>;
        Delegate excluir = ExcluirAsync<TServico, T, TDados, TResumo>;
        var grupo = rotas.MapGroup($"/{recurso}").WithTags("Cadastros");
        grupo.MapGet("/", listar);
        grupo.MapGet("/{id:guid}", obter);
        grupo.MapPost("/", criar);
        grupo.MapPut("/{id:guid}", alterar);
        grupo.MapDelete("/{id:guid}", excluir);
        return grupo;
    }

    private static void MapearMesclavel<TServico, T, TDados, TResumo>(this IEndpointRouteBuilder rotas, string recurso)
        where TServico : ServicoCadastroMesclavel<T, TDados, TResumo>
        where T : Cadastro, new()
        where TDados : IDadosCadastro
        where TResumo : IResumoCadastro
    {
        Delegate mesclar = MesclarAsync<TServico, T, TDados, TResumo>;
        rotas.MapearCadastro<TServico, T, TDados, TResumo>(recurso).MapPost("/{id:guid}/mesclar", mesclar);
    }

    private static async Task<Ok<Pagina<TResumo>>> ListarAsync<TServico, T, TDados, TResumo>(
        [AsParameters] Paginacao paginacao,
        TServico servico,
        CancellationToken cancelamento)
        where TServico : ServicoCadastro<T, TDados, TResumo>
        where T : Cadastro, new()
        where TDados : IDadosCadastro
        where TResumo : IResumoCadastro =>
        TypedResults.Ok(await servico.ListarAsync(paginacao, cancelamento));

    private static async Task<Ok<TResumo>> ObterAsync<TServico, T, TDados, TResumo>(
        Guid id,
        TServico servico,
        CancellationToken cancelamento)
        where TServico : ServicoCadastro<T, TDados, TResumo>
        where T : Cadastro, new()
        where TDados : IDadosCadastro
        where TResumo : IResumoCadastro =>
        TypedResults.Ok(await servico.ObterAsync(id, cancelamento));

    private static async Task<Created<TResumo>> CriarAsync<TServico, T, TDados, TResumo>(
        TDados dados,
        HttpRequest requisicao,
        TServico servico,
        CancellationToken cancelamento)
        where TServico : ServicoCadastro<T, TDados, TResumo>
        where T : Cadastro, new()
        where TDados : IDadosCadastro
        where TResumo : IResumoCadastro
    {
        var criado = await servico.CriarAsync(dados.Id, dados, cancelamento);
        return TypedResults.Created($"{requisicao.Path.Value!.TrimEnd('/')}/{criado.Id}", criado);
    }

    private static async Task<Ok<TResumo>> AlterarAsync<TServico, T, TDados, TResumo>(
        Guid id,
        TDados dados,
        [FromHeader(Name = "If-Match")] string? rev,
        TServico servico,
        CancellationToken cancelamento)
        where TServico : ServicoCadastro<T, TDados, TResumo>
        where T : Cadastro, new()
        where TDados : IDadosCadastro
        where TResumo : IResumoCadastro =>
        TypedResults.Ok(await servico.AlterarAsync(id, RevEsperada.Ler(rev), dados, cancelamento));

    private static async Task<NoContent> ExcluirAsync<TServico, T, TDados, TResumo>(
        Guid id,
        [FromHeader(Name = "If-Match")] string? rev,
        TServico servico,
        CancellationToken cancelamento)
        where TServico : ServicoCadastro<T, TDados, TResumo>
        where T : Cadastro, new()
        where TDados : IDadosCadastro
        where TResumo : IResumoCadastro
    {
        await servico.ExcluirAsync(id, RevEsperada.Ler(rev), cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<TResumo>> MesclarAsync<TServico, T, TDados, TResumo>(
        Guid id,
        DadosMesclagem dados,
        [FromHeader(Name = "If-Match")] string? rev,
        TServico servico,
        CancellationToken cancelamento)
        where TServico : ServicoCadastroMesclavel<T, TDados, TResumo>
        where T : Cadastro, new()
        where TDados : IDadosCadastro
        where TResumo : IResumoCadastro =>
        TypedResults.Ok(await servico.MesclarAsync(id, RevEsperada.Ler(rev), dados.DestinoId, cancelamento));
}
