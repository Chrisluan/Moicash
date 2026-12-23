using System.Text.Json;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Auditoria;

public sealed record RegistroResumo(
    Guid Id,
    DateTime CriadoEm,
    string? Usuario,
    string? Ip,
    string Entidade,
    Guid EntidadeId,
    AcaoAuditoria Acao,
    JsonElement? Antes,
    JsonElement? Depois);

public sealed class ServicoAuditoria(FinancasContexto contexto, SessaoAtual sessao)
{
    public async Task<Pagina<RegistroResumo>> ListarAsync(Paginacao paginacao, CancellationToken cancelamento)
    {
        sessao.ExigirAdministrador();
        var registros = await contexto.Auditorias.AsNoTracking()
            .Where(a => paginacao.Cursor == null || a.Id < paginacao.Cursor)
            .OrderByDescending(a => a.Id)
            .Take(paginacao.Limite + 1)
            .ToListAsync(cancelamento);
        var autores = registros.Select(r => r.UsuarioId).Distinct().ToList();
        var nomes = await contexto.Usuarios
            .Where(u => autores.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nome, cancelamento);
        var itens = registros.ConvertAll(r => new RegistroResumo(
            r.Id,
            r.CriadoEm,
            r.UsuarioId is { } autor ? nomes.GetValueOrDefault(autor) : null,
            r.Ip,
            r.Entidade,
            r.EntidadeId,
            r.Acao,
            LerJson(r.Antes),
            LerJson(r.Depois)));
        return Pagina.Montar(itens, paginacao.Limite, r => r.Id);
    }

    private static JsonElement? LerJson(string? texto) =>
        texto is null ? null : JsonSerializer.Deserialize<JsonElement>(texto);
}

public static class Endpoints
{
    public static void MapearAuditoria(this IEndpointRouteBuilder rotas) =>
        rotas.MapGet("/auditoria", async ([AsParameters] Paginacao paginacao, ServicoAuditoria servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ListarAsync(paginacao, cancelamento))).WithTags("Auditoria");
}
