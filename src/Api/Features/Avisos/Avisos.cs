using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Avisos;
using Dominio.Comum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Avisos;

public sealed record DadosPreferencias(
    [property: Required] IReadOnlyList<QuadroPainel> Painel,
    bool AvisarVencimentos,
    bool AvisarPorEmail,
    int AntecedenciaDias,
    int Hora);

public sealed record PreferenciasResumo(
    long Rev,
    IReadOnlyList<QuadroPainel> Painel,
    bool AvisarVencimentos,
    bool AvisarPorEmail,
    int AntecedenciaDias,
    int Hora)
{
    public static PreferenciasResumo De(Preferencia preferencia) => new(
        preferencia.Rev,
        preferencia.Painel,
        preferencia.AvisarVencimentos,
        preferencia.AvisarPorEmail,
        preferencia.AntecedenciaDias,
        preferencia.Hora);
}

public sealed record NotificacaoResumo(Guid Id, TipoNotificacao Tipo, DateOnly Data, string Titulo, string Texto, bool Lida);

public sealed record PaginaNotificacoes(IReadOnlyList<NotificacaoResumo> Itens, int NaoLidas, Guid? Proximo);

public sealed class ServicoPreferencias(FinancasContexto contexto, SessaoAtual sessao)
{
    public async Task<PreferenciasResumo> ObterAsync(CancellationToken cancelamento) =>
        PreferenciasResumo.De(await BuscarAsync(cancelamento) ?? new Preferencia());

    public Task<PreferenciasResumo> SalvarAsync(long rev, DadosPreferencias dados, CancellationToken cancelamento) =>
        contexto.ComTravaAsync(
            sessao.Membro.TenantId,
            async () =>
            {
                var preferencia = await BuscarAsync(cancelamento);
                if (preferencia is null)
                {
                    preferencia = new Preferencia { Id = Guid.CreateVersion7(), MembroId = sessao.Membro.Id };
                    contexto.Preferencias.Add(preferencia);
                }

                RevEsperada.Conferir(preferencia, rev);
                preferencia.Definir(
                    dados.Painel, dados.AvisarVencimentos, dados.AvisarPorEmail, dados.AntecedenciaDias, dados.Hora);
                await contexto.SaveChangesAsync(cancelamento);
                return PreferenciasResumo.De(preferencia);
            },
            cancelamento);

    private Task<Preferencia?> BuscarAsync(CancellationToken cancelamento)
    {
        var membroId = sessao.Membro.Id;
        return contexto.Preferencias.SingleOrDefaultAsync(p => p.MembroId == membroId, cancelamento);
    }
}

public sealed class ServicoNotificacoes(FinancasContexto contexto, SessaoAtual sessao, TimeProvider relogio)
{
    public async Task<PaginaNotificacoes> ListarAsync(Guid? cursor, int limite, CancellationToken cancelamento)
    {
        var itens = await Minhas().AsNoTracking()
            .Where(n => cursor == null || n.Id < cursor)
            .OrderByDescending(n => n.Id)
            .Take(limite + 1)
            .ToListAsync(cancelamento);
        var pagina = Pagina.Montar(itens, limite, n => n.Id);
        return new PaginaNotificacoes(
            pagina.Itens.Select(n => new NotificacaoResumo(n.Id, n.Tipo, n.Data, n.Titulo, n.Texto, n.LidaEm is not null)).ToList(),
            await Minhas().CountAsync(n => n.LidaEm == null, cancelamento),
            pagina.Proximo);
    }

    public async Task LerAsync(Guid id, CancellationToken cancelamento)
    {
        var notificacao = await Minhas().SingleOrDefaultAsync(n => n.Id == id, cancelamento) ?? throw ErroAplicacao.NaoEncontrado();
        await MarcarAsync([notificacao], cancelamento);
    }

    public async Task LerTodasAsync(CancellationToken cancelamento) =>
        await MarcarAsync(await Minhas().Where(n => n.LidaEm == null).ToListAsync(cancelamento), cancelamento);

    private Task<int> MarcarAsync(List<Notificacao> notificacoes, CancellationToken cancelamento)
    {
        var agora = relogio.GetUtcNow().UtcDateTime;
        notificacoes.ForEach(n => n.LidaEm ??= agora);
        return contexto.SaveChangesAsync(cancelamento);
    }

    private IQueryable<Notificacao> Minhas()
    {
        var membroId = sessao.Membro.Id;
        return contexto.Notificacoes.Where(n => n.MembroId == membroId);
    }
}

public static class Endpoints
{
    public static void MapearAvisos(this IEndpointRouteBuilder rotas)
    {
        rotas.MapGet("/preferencias", async (ServicoPreferencias servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ObterAsync(cancelamento))).WithTags("Avisos");
        rotas.MapPut("/preferencias", async (
            DadosPreferencias dados,
            [FromHeader(Name = "If-Match")] string? rev,
            ServicoPreferencias servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.SalvarAsync(RevEsperada.Ler(rev), dados, cancelamento))).WithTags("Avisos");
        rotas.MapGet("/notificacoes", async (
            Guid? cursor,
            [Range(1, 50)][DefaultValue(20)] int? limite,
            ServicoNotificacoes servico,
            CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ListarAsync(cursor, limite ?? 20, cancelamento))).WithTags("Avisos");
        rotas.MapPost("/notificacoes/{id:guid}/ler", async (Guid id, ServicoNotificacoes servico, CancellationToken cancelamento) =>
        {
            await servico.LerAsync(id, cancelamento);
            return TypedResults.NoContent();
        }).WithTags("Avisos");
        rotas.MapPost("/notificacoes/ler-todas", async (ServicoNotificacoes servico, CancellationToken cancelamento) =>
        {
            await servico.LerTodasAsync(cancelamento);
            return TypedResults.NoContent();
        }).WithTags("Avisos");
    }
}
