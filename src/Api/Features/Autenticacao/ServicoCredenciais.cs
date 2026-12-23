using System.Buffers.Text;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Autenticacao;

public sealed class ServicoCredenciais(
    FinancasContexto contexto,
    ServicoSenha senhas,
    IDataProtectionProvider protecao,
    TimeProvider relogio)
{
    private const int MaximoFalhas = 10;

    private static readonly TimeSpan TempoBloqueio = TimeSpan.FromMinutes(15);

    private readonly IDataProtector protetor = protecao.CreateProtector("mfa");

    public async Task<Usuario> ValidarAsync(string email, string senha, string? codigoMfa, CancellationToken cancelamento)
    {
        var normalizado = Usuario.NormalizarEmail(email);
        var usuario = await contexto.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Email == normalizado, cancelamento);
        await ConferirSenhaAsync(usuario, senha, cancelamento);
        if (usuario!.MfaAtivadoEm is not null)
        {
            await ConferirMfaAsync(usuario, codigoMfa, cancelamento);
        }

        await contexto.Usuarios.Where(u => u.Id == usuario.Id && u.FalhasLogin > 0)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.FalhasLogin, 0), cancelamento);
        return usuario;
    }

    public async Task ConferirSenhaAsync(Usuario? usuario, string senha, CancellationToken cancelamento)
    {
        if (usuario?.BloqueadoAte > relogio.GetUtcNow().UtcDateTime)
        {
            throw new ErroAplicacao(TipoErro.MuitasTentativas, "conta_bloqueada", "Muitas tentativas. Aguarde alguns minutos");
        }

        if (!senhas.Conferir(usuario?.SenhaHash, senha))
        {
            await RegistrarFalhaAsync(usuario, cancelamento);
            throw new ErroAplicacao(TipoErro.NaoAutenticado, "credenciais_invalidas", "E-mail ou senha incorretos");
        }
    }

    public async Task ConferirMfaAsync(Usuario usuario, string? codigo, CancellationToken cancelamento)
    {
        if (string.IsNullOrWhiteSpace(codigo))
        {
            throw new ErroAplicacao(TipoErro.NaoAutenticado, "mfa_necessario", "Informe o código do aplicativo autenticador");
        }

        if (!await ConsumirTotpAsync(usuario, codigo, cancelamento)
            && !await ConsumirCodigoRecuperacaoAsync(usuario.Id, codigo, cancelamento))
        {
            await RegistrarFalhaAsync(usuario, cancelamento);
            throw new ErroAplicacao(TipoErro.NaoAutenticado, "mfa_invalido", "Código incorreto ou já utilizado");
        }
    }

    public async Task<bool> ConsumirTotpAsync(Usuario usuario, string codigo, CancellationToken cancelamento)
    {
        if (usuario.MfaSegredo is null
            || Totp.Validar(LerSegredo(usuario.MfaSegredo), codigo, relogio.GetUtcNow()) is not { } passo)
        {
            return false;
        }

        return await contexto.Usuarios
            .Where(u => u.Id == usuario.Id && u.MfaUltimoPasso < passo)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.MfaUltimoPasso, passo), cancelamento) == 1;
    }

    public string ProtegerSegredo(byte[] segredo) => protetor.Protect(Base64Url.EncodeToString(segredo));

    private byte[] LerSegredo(string protegido) => Base64Url.DecodeFromChars(protetor.Unprotect(protegido));

    private async Task<bool> ConsumirCodigoRecuperacaoAsync(Guid usuarioId, string codigo, CancellationToken cancelamento)
    {
        var hash = Segredos.HashCodigoRecuperacao(codigo);
        var agora = relogio.GetUtcNow().UtcDateTime;
        return await contexto.CodigosRecuperacao
            .Where(c => c.UsuarioId == usuarioId && c.CodigoHash == hash && c.UsadoEm == null)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.UsadoEm, agora), cancelamento) == 1;
    }

    private async Task RegistrarFalhaAsync(Usuario? usuario, CancellationToken cancelamento)
    {
        if (usuario is null)
        {
            return;
        }

        var bloqueio = relogio.GetUtcNow().UtcDateTime + TempoBloqueio;
        var conta = contexto.Usuarios.Where(u => u.Id == usuario.Id);
        await conta.ExecuteUpdateAsync(u => u.SetProperty(x => x.FalhasLogin, x => x.FalhasLogin + 1), cancelamento);
        await conta.Where(u => u.FalhasLogin >= MaximoFalhas).ExecuteUpdateAsync(
            u => u.SetProperty(x => x.FalhasLogin, 0).SetProperty(x => x.BloqueadoAte, bloqueio), cancelamento);
    }
}
