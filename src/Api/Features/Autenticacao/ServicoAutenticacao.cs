using Api.Features.Espacos;
using Api.Infra.Email;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Autenticacao;

public sealed class ServicoAutenticacao(
    FinancasContexto contexto,
    ContextoAtual atual,
    ServicoEspacos espacos,
    ServicoSenha senhas,
    ServicoSessao sessoes,
    ServicoTokensUsuario tokens,
    IEnviadorEmail email,
    TimeProvider relogio)
{
    private DateTime Agora => relogio.GetUtcNow().UtcDateTime;

    public async Task CadastrarAsync(DadosCadastro dados, string? ip, CancellationToken cancelamento)
    {
        var endereco = Usuario.NormalizarEmail(dados.Email);
        if (await contexto.Usuarios.AnyAsync(u => u.Email == endereco, cancelamento))
        {
            throw ErroAplicacao.Conflito("email_em_uso", "Já existe uma conta com este e-mail");
        }

        var usuario = new Usuario
        {
            Id = Guid.CreateVersion7(),
            Email = endereco,
            Nome = dados.Nome.Trim(),
            SenhaHash = senhas.Gerar(dados.Senha),
            CriadoEm = Agora,
        };
        atual.DefinirAutor(usuario.Id, ip);
        await using (var transacao = await contexto.Database.BeginTransactionAsync(cancelamento))
        {
            contexto.Usuarios.Add(usuario);
            await espacos.CriarComDonoAsync(usuario.Id, dados.NomeEspaco, dados.TipoEspaco, cancelamento);
            await transacao.CommitAsync(cancelamento);
        }

        await sessoes.IniciarWebAsync(usuario.Id, cancelamento);
        if (email.UrlApp is not null)
        {
            await tokens.EnviarConfirmacaoAsync(usuario, cancelamento);
        }
    }

    public async Task RecuperarSenhaAsync(string enderecoInformado, CancellationToken cancelamento)
    {
        if (email.UrlApp is null)
        {
            throw new ErroAplicacao(TipoErro.Indisponivel, "email_desligado", "O envio de e-mail não está configurado");
        }

        var endereco = Usuario.NormalizarEmail(enderecoInformado);
        var usuario = await contexto.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Email == endereco, cancelamento);
        if (usuario is not null)
        {
            await tokens.EnviarRecuperacaoAsync(usuario, cancelamento);
        }
    }

    public async Task RedefinirSenhaAsync(DadosRedefinicao dados, CancellationToken cancelamento)
    {
        var hash = senhas.Gerar(dados.NovaSenha);
        var agora = Agora;
        await using var transacao = await contexto.Database.BeginTransactionAsync(cancelamento);
        var usuarioId = await tokens.ConsumirAsync(dados.Token, FinalidadeToken.RecuperarSenha, cancelamento);
        await contexto.Usuarios.Where(u => u.Id == usuarioId).ExecuteUpdateAsync(
            u => u.SetProperty(x => x.SenhaHash, hash)
                .SetProperty(x => x.EmailConfirmadoEm, x => x.EmailConfirmadoEm ?? agora)
                .SetProperty(x => x.FalhasLogin, 0)
                .SetProperty(x => x.BloqueadoAte, (DateTime?)null),
            cancelamento);
        await sessoes.RevogarDoUsuarioAsync(usuarioId, null, cancelamento);
        await transacao.CommitAsync(cancelamento);
    }

    public async Task ConfirmarEmailAsync(string token, CancellationToken cancelamento)
    {
        var agora = Agora;
        var usuarioId = await tokens.ConsumirAsync(token, FinalidadeToken.ConfirmarEmail, cancelamento);
        await contexto.Usuarios.Where(u => u.Id == usuarioId)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.EmailConfirmadoEm, agora), cancelamento);
    }
}
