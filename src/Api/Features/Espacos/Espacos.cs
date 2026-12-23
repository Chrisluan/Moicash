using System.ComponentModel.DataAnnotations;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Features.Espacos;

public sealed record DadosEspaco([property: Required, StringLength(120)] string Nome, TipoTenant Tipo);

public sealed record EspacoCriado(Guid Id);

public sealed class ServicoEspacos(
    FinancasContexto contexto,
    ContextoAtual atual,
    ConsultasGlobais consultas,
    ServicoSessao sessoes,
    SessaoAtual sessao,
    TimeProvider relogio)
{
    public async Task<Guid> CriarComDonoAsync(Guid usuarioId, string nome, TipoTenant tipo, CancellationToken cancelamento)
    {
        var tenant = new Tenant
        {
            Id = Guid.CreateVersion7(),
            Nome = nome.Trim(),
            Tipo = tipo,
            CriadoEm = relogio.GetUtcNow().UtcDateTime,
        };
        contexto.Tenants.Add(tenant);
        await contexto.SaveChangesAsync(cancelamento);
        atual.DefinirTenant(tenant.Id);
        contexto.Membros.Add(new Membro { Id = Guid.CreateVersion7(), UsuarioId = usuarioId, Papel = Papel.Dono });
        await contexto.SaveChangesAsync(cancelamento);
        return tenant.Id;
    }

    public async Task<Guid> CriarAsync(DadosEspaco dados, CancellationToken cancelamento)
    {
        await using var transacao = await contexto.Database.BeginTransactionAsync(cancelamento);
        var id = await CriarComDonoAsync(sessao.UsuarioId, dados.Nome, dados.Tipo, cancelamento);
        await sessoes.SelecionarEspacoAsync(sessao.Id, id, cancelamento);
        await transacao.CommitAsync(cancelamento);
        return id;
    }

    public async Task SelecionarAsync(Guid id, CancellationToken cancelamento)
    {
        _ = await consultas.MembroAsync(id, sessao.UsuarioId, cancelamento) ?? throw ErroAplicacao.NaoEncontrado();
        await sessoes.SelecionarEspacoAsync(sessao.Id, id, cancelamento);
    }
}

public static class Endpoints
{
    public static void MapearEspacos(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/espacos").WithTags("Espacos");
        grupo.MapPost("/", CriarAsync);
        grupo.MapPost("/{id:guid}/selecionar", SelecionarAsync);
    }

    private static async Task<Ok<EspacoCriado>> CriarAsync(
        DadosEspaco dados,
        ServicoEspacos servico,
        CancellationToken cancelamento) =>
        TypedResults.Ok(new EspacoCriado(await servico.CriarAsync(dados, cancelamento)));

    private static async Task<NoContent> SelecionarAsync(Guid id, ServicoEspacos servico, CancellationToken cancelamento)
    {
        await servico.SelecionarAsync(id, cancelamento);
        return TypedResults.NoContent();
    }
}
