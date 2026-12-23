using System.Security.Claims;
using Dados;
using Dominio.Acesso;
using Microsoft.EntityFrameworkCore;

namespace Api.Infra.Seguranca;

public sealed class MiddlewareSessao(RequestDelegate proximo)
{
    private static readonly TimeSpan IntervaloUso = TimeSpan.FromMinutes(5);

    public async Task InvokeAsync(
        HttpContext http,
        FinancasContexto contexto,
        ConsultasGlobais consultas,
        SessaoAtual sessaoAtual,
        ContextoAtual atual,
        TimeProvider relogio)
    {
        if (http.User.Identity?.IsAuthenticated == true)
        {
            var agora = relogio.GetUtcNow().UtcDateTime;
            var sessao = await BuscarAsync(contexto, http.User, agora, http.RequestAborted);
            if (sessao is null)
            {
                http.User = new ClaimsPrincipal(new ClaimsIdentity());
            }
            else
            {
                await RegistrarUsoAsync(contexto, sessao, agora, http.RequestAborted);
                atual.DefinirAutor(sessao.UsuarioId, http.Connection.RemoteIpAddress?.ToString());
                await DefinirMembroAsync(consultas, sessaoAtual, atual, sessao, http.RequestAborted);
            }
        }

        await proximo(http);
    }

    private static async Task DefinirMembroAsync(
        ConsultasGlobais consultas,
        SessaoAtual sessaoAtual,
        ContextoAtual atual,
        Sessao sessao,
        CancellationToken cancelamento)
    {
        var membro = sessao.TenantId is { } tenantId
            ? await consultas.MembroAsync(tenantId, sessao.UsuarioId, cancelamento)
            : null;
        if (membro is not null)
        {
            atual.DefinirTenant(membro.TenantId);
        }

        sessaoAtual.Definir(sessao, membro);
    }

    private static async Task<Sessao?> BuscarAsync(
        FinancasContexto contexto,
        ClaimsPrincipal usuario,
        DateTime agora,
        CancellationToken cancelamento) =>
        Guid.TryParse(usuario.FindFirstValue(ServicoSessao.ClaimSessao), out var id)
            ? await contexto.Sessoes.AsNoTracking().SingleOrDefaultAsync(
                s => s.Id == id && s.RevogadaEm == null && s.ExpiraEm > agora, cancelamento)
            : null;

    private static async Task RegistrarUsoAsync(
        FinancasContexto contexto,
        Sessao sessao,
        DateTime agora,
        CancellationToken cancelamento)
    {
        if (agora - sessao.UltimoUsoEm < IntervaloUso)
        {
            return;
        }

        var expira = agora + ServicoSessao.Validade;
        await contexto.Sessoes.Where(s => s.Id == sessao.Id).ExecuteUpdateAsync(
            s => s.SetProperty(x => x.UltimoUsoEm, agora).SetProperty(x => x.ExpiraEm, expira), cancelamento);
    }
}
