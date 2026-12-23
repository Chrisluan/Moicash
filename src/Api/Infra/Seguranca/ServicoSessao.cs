using System.Security.Claims;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Api.Infra.Seguranca;

public sealed record TokensMobile(string AccessToken, string RefreshToken, int ExpiraEmSegundos);

public sealed class ServicoSessao(
    FinancasContexto contexto,
    ConsultasGlobais consultas,
    IHttpContextAccessor acessoHttp,
    IOptionsMonitor<BearerTokenOptions> opcoesBearer,
    TimeProvider relogio)
{
    public const string ClaimSessao = "sid";

    public static readonly TimeSpan Validade = TimeSpan.FromDays(30);

    private static readonly TimeSpan ValidadeAccessToken = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ValidadeRefresh = TimeSpan.FromDays(60);

    private HttpContext Http => acessoHttp.HttpContext!;

    private DateTime Agora => relogio.GetUtcNow().UtcDateTime;

    public async Task IniciarWebAsync(Guid usuarioId, CancellationToken cancelamento)
    {
        var sessao = await CriarAsync(usuarioId, TipoSessao.Web, cancelamento);
        await contexto.SaveChangesAsync(cancelamento);
        await Http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            Principal(sessao.Id, CookieAuthenticationDefaults.AuthenticationScheme),
            new AuthenticationProperties { IsPersistent = true });
    }

    public async Task<TokensMobile> IniciarMobileAsync(Guid usuarioId, CancellationToken cancelamento)
    {
        var sessao = await CriarAsync(usuarioId, TipoSessao.Mobile, cancelamento);
        return await EmitirTokensAsync(sessao.Id, cancelamento);
    }

    public async Task<TokensMobile> RenovarAsync(string refreshToken, CancellationToken cancelamento)
    {
        var agora = Agora;
        var hash = Segredos.Hash(refreshToken);
        var token = await contexto.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == hash, cancelamento)
            ?? throw RefreshInvalido();
        var ativa = await contexto.Sessoes.AnyAsync(
            s => s.Id == token.SessaoId && s.RevogadaEm == null && s.ExpiraEm > agora, cancelamento);
        if (!ativa || agora - token.CriadoEm > ValidadeRefresh)
        {
            throw RefreshInvalido();
        }

        var consumidos = await contexto.RefreshTokens
            .Where(t => t.Id == token.Id && t.UsadoEm == null)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.UsadoEm, agora), cancelamento);
        if (consumidos == 0)
        {
            await RevogarAsync(token.SessaoId, cancelamento);
            throw RefreshInvalido();
        }

        return await EmitirTokensAsync(token.SessaoId, cancelamento);
    }

    public Task RevogarAsync(Guid sessaoId, CancellationToken cancelamento) =>
        RevogarAsync(contexto.Sessoes.Where(s => s.Id == sessaoId), cancelamento);

    public Task<int> RevogarDoUsuarioAsync(Guid usuarioId, Guid? exceto, CancellationToken cancelamento) =>
        RevogarAsync(contexto.Sessoes.Where(s => s.UsuarioId == usuarioId && s.Id != exceto), cancelamento);

    public async Task SelecionarEspacoAsync(Guid sessaoId, Guid tenantId, CancellationToken cancelamento) =>
        await contexto.Sessoes.Where(s => s.Id == sessaoId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.TenantId, tenantId), cancelamento);

    private static ErroAplicacao RefreshInvalido() =>
        new(TipoErro.NaoAutenticado, "refresh_invalido", "Entre novamente");

    private static ClaimsPrincipal Principal(Guid sessaoId, string esquema) =>
        new(new ClaimsIdentity([new Claim(ClaimSessao, sessaoId.ToString())], esquema));

    private Task<int> RevogarAsync(IQueryable<Sessao> sessoes, CancellationToken cancelamento)
    {
        var agora = Agora;
        return sessoes.Where(s => s.RevogadaEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevogadaEm, agora), cancelamento);
    }

    private async Task<Sessao> CriarAsync(Guid usuarioId, TipoSessao tipo, CancellationToken cancelamento)
    {
        var agora = Agora;
        var agente = Http.Request.Headers.UserAgent.ToString();
        var sessao = new Sessao
        {
            Id = Guid.CreateVersion7(),
            UsuarioId = usuarioId,
            TenantId = await EscolherEspacoAsync(usuarioId, cancelamento),
            Tipo = tipo,
            Ip = Http.Connection.RemoteIpAddress?.ToString(),
            Agente = agente.Length > 300 ? agente[..300] : agente,
            CriadoEm = agora,
            UltimoUsoEm = agora,
            ExpiraEm = agora + Validade,
        };
        contexto.Sessoes.Add(sessao);
        return sessao;
    }

    private async Task<Guid?> EscolherEspacoAsync(Guid usuarioId, CancellationToken cancelamento)
    {
        var espacos = await consultas.EspacosAsync(usuarioId, cancelamento);
        var ultimo = await contexto.Sessoes
            .Where(s => s.UsuarioId == usuarioId)
            .OrderByDescending(s => s.UltimoUsoEm)
            .Select(s => s.TenantId)
            .FirstOrDefaultAsync(cancelamento);
        return espacos.Any(e => e.Id == ultimo) ? ultimo : espacos.FirstOrDefault()?.Id;
    }

    private async Task<TokensMobile> EmitirTokensAsync(Guid sessaoId, CancellationToken cancelamento)
    {
        var refresh = Segredos.GerarToken();
        contexto.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            SessaoId = sessaoId,
            TokenHash = Segredos.Hash(refresh),
            CriadoEm = Agora,
        });
        await contexto.SaveChangesAsync(cancelamento);
        var propriedades = new AuthenticationProperties { ExpiresUtc = relogio.GetUtcNow() + ValidadeAccessToken };
        var ticket = new AuthenticationTicket(
            Principal(sessaoId, BearerTokenDefaults.AuthenticationScheme),
            propriedades,
            BearerTokenDefaults.AuthenticationScheme);
        var acesso = opcoesBearer.Get(BearerTokenDefaults.AuthenticationScheme).BearerTokenProtector.Protect(ticket);
        return new TokensMobile(acesso, refresh, (int)ValidadeAccessToken.TotalSeconds);
    }
}
