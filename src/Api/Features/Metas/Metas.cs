using Api.Features.Cadastros;
using Api.Features.Relatorios;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Metas;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Metas;

public sealed record DadosMeta(
    string Nome,
    TipoMeta Tipo,
    long ValorCentavos,
    DateOnly Inicio,
    DateOnly? Fim = null,
    Guid? CategoriaId = null,
    Guid? CentroId = null,
    Guid? ProjetoId = null,
    string Moeda = Conta.MoedaPadrao,
    bool Arquivada = false,
    Guid? Id = null) : IDadosCadastro;

public sealed record MetaResumo(
    Guid Id,
    long Rev,
    string Nome,
    TipoMeta Tipo,
    long ValorCentavos,
    DateOnly Inicio,
    DateOnly? Fim,
    Guid? CategoriaId,
    Guid? CentroId,
    Guid? ProjetoId,
    string Moeda,
    bool Arquivada) : IResumoCadastro;

public sealed class ServicoMetas(FinancasContexto contexto, SessaoAtual sessao)
    : ServicoCadastro<Meta, DadosMeta, MetaResumo>(contexto, sessao)
{
    public override bool PodeLer => Sessao.Nivel(Modulo.Metas) >= NivelAcesso.Leitura;

    protected override Modulo ModuloDono => Modulo.Metas;

    public override MetaResumo Resumir(Meta entidade) => new(
        entidade.Id,
        entidade.Rev,
        entidade.Nome,
        entidade.Tipo,
        entidade.ValorCentavos,
        entidade.Inicio,
        entidade.Fim,
        entidade.CategoriaId,
        entidade.CentroId,
        entidade.ProjetoId,
        entidade.Moeda,
        entidade.Arquivada);

    protected override Task<bool> EmUsoAsync(Guid id, CancellationToken cancelamento) => Task.FromResult(false);

    protected override async Task PreencherAsync(Meta entidade, DadosMeta dados, CancellationToken cancelamento)
    {
        entidade.DefinirAlvo(dados.Tipo, dados.CategoriaId, dados.CentroId, dados.ProjetoId);
        entidade.DefinirValor(dados.ValorCentavos, dados.Inicio, dados.Fim);
        entidade.Moeda = Conta.ValidarMoeda(dados.Moeda);
        if (!await AlvoExisteAsync(entidade, cancelamento))
        {
            throw ErroAplicacao.Invalido("referencia_invalida", "O cadastro informado não existe neste espaço");
        }

        var parecidas = await Contexto.Metas.AsNoTracking()
            .Where(m => m.Tipo == entidade.Tipo && m.Id != entidade.Id)
            .ToListAsync(cancelamento);
        if (parecidas.Exists(entidade.Sobrepoe))
        {
            throw ErroAplicacao.Conflito("meta_sobreposta", "Já existe uma meta igual neste período");
        }
    }

    private async Task<bool> AlvoExisteAsync(Meta meta, CancellationToken cancelamento) => meta.Tipo switch
    {
        TipoMeta.Categoria => await Contexto.Categorias.AnyAsync(c => c.Id == meta.CategoriaId, cancelamento),
        TipoMeta.Centro => await Contexto.Centros.AnyAsync(c => c.Id == meta.CentroId, cancelamento),
        TipoMeta.Projeto => await Contexto.Projetos.AnyAsync(p => p.Id == meta.ProjetoId, cancelamento),
        _ => true,
    };
}

public static class Endpoints
{
    public static void MapearMetas(this IEndpointRouteBuilder rotas)
    {
        rotas.MapearCadastro<ServicoMetas, Meta, DadosMeta, MetaResumo>("metas").WithTags("Metas");
        rotas.MapGet("/metas/acompanhamento", async (
            DateOnly de,
            DateOnly ate,
            ServicoAcompanhamento servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.AcompanharAsync(de, ate, cancelamento))).WithTags("Metas");
    }
}
