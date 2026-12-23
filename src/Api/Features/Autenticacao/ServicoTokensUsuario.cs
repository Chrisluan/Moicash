using Api.Infra.Email;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Autenticacao;

public sealed class ServicoTokensUsuario(FinancasContexto contexto, IEnviadorEmail email, TimeProvider relogio)
{
    private static readonly TimeSpan ValidadeConfirmacao = TimeSpan.FromDays(3);
    private static readonly TimeSpan ValidadeRecuperacao = TimeSpan.FromHours(1);

    private DateTime Agora => relogio.GetUtcNow().UtcDateTime;

    public async Task EnviarConfirmacaoAsync(Usuario usuario, CancellationToken cancelamento)
    {
        var token = await CriarAsync(usuario.Id, FinalidadeToken.ConfirmarEmail, ValidadeConfirmacao, cancelamento);
        email.Enfileirar(new MensagemEmail(
            usuario.Email,
            "Confirme seu e-mail",
            $"Olá, {usuario.Nome}.\n\nConfirme seu e-mail em até 3 dias:\n{email.UrlApp}/confirmar-email#{token}"));
    }

    public async Task EnviarRecuperacaoAsync(Usuario usuario, CancellationToken cancelamento)
    {
        var token = await CriarAsync(usuario.Id, FinalidadeToken.RecuperarSenha, ValidadeRecuperacao, cancelamento);
        email.Enfileirar(new MensagemEmail(
            usuario.Email,
            "Redefina sua senha",
            $"Olá, {usuario.Nome}.\n\nCrie uma nova senha em até 1 hora:\n{email.UrlApp}/redefinir-senha#{token}\n\nSe não foi você, ignore esta mensagem."));
    }

    public async Task<Guid> ConsumirAsync(string token, FinalidadeToken finalidade, CancellationToken cancelamento)
    {
        var hash = Segredos.Hash(token);
        var agora = Agora;
        var validos = contexto.TokensUsuario.Where(
            t => t.TokenHash == hash && t.Finalidade == finalidade && t.UsadoEm == null && t.ExpiraEm > agora);
        var usuarioId = await validos.Select(t => (Guid?)t.UsuarioId).SingleOrDefaultAsync(cancelamento);
        var consumidos = await validos.ExecuteUpdateAsync(t => t.SetProperty(x => x.UsadoEm, agora), cancelamento);
        return consumidos == 1 && usuarioId is { } id
            ? id
            : throw ErroAplicacao.Invalido("token_invalido", "Este link expirou ou já foi usado");
    }

    private async Task<string> CriarAsync(
        Guid usuarioId,
        FinalidadeToken finalidade,
        TimeSpan validade,
        CancellationToken cancelamento)
    {
        var agora = Agora;
        await contexto.TokensUsuario
            .Where(t => t.UsuarioId == usuarioId && t.Finalidade == finalidade && t.UsadoEm == null)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.UsadoEm, agora), cancelamento);
        var token = Segredos.GerarToken();
        contexto.TokensUsuario.Add(new TokenUsuario
        {
            Id = Guid.CreateVersion7(),
            UsuarioId = usuarioId,
            Finalidade = finalidade,
            TokenHash = Segredos.Hash(token),
            ExpiraEm = agora + validade,
        });
        await contexto.SaveChangesAsync(cancelamento);
        return token;
    }
}
