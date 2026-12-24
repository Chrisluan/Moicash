using System.Text.Json;
using Api.Features.Autenticacao;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.MinhaConta;

public sealed class ServicoConta(
    FinancasContexto contexto,
    SessaoAtual sessao,
    ConsultasGlobais consultas,
    ServicoCredenciais credenciais,
    ServicoSenha senhas,
    ServicoSessao sessoes,
    ServicoTokensUsuario tokens,
    Administradores administradores,
    TimeProvider relogio)
{
    private const int QuantidadeCodigos = 10;

    private DateTime Agora => relogio.GetUtcNow().UtcDateTime;

    public async Task<Perfil> PerfilAsync(CancellationToken cancelamento)
    {
        var usuario = await UsuarioAsync(cancelamento);
        var espacos = await consultas.EspacosAsync(usuario.Id, cancelamento);
        var membro = sessao.MembroOuNulo;
        var acessos = membro is null
            ? []
            : Enum.GetValues<Modulo>().ToDictionary(m => JsonNamingPolicy.CamelCase.ConvertName(m.ToString()), sessao.Nivel);
        return new Perfil(
            usuario.Id,
            usuario.Nome,
            usuario.Email,
            usuario.EmailConfirmadoEm is not null,
            usuario.MfaAtivadoEm is not null,
            administradores.Inclui(usuario),
            espacos.SingleOrDefault(e => e.Id == membro?.TenantId),
            acessos,
            espacos);
    }

    public async Task<List<SessaoAtiva>> SessoesAsync(CancellationToken cancelamento)
    {
        var agora = Agora;
        var usuarioId = sessao.UsuarioId;
        var atualId = sessao.Id;
        return await contexto.Sessoes
            .Where(s => s.UsuarioId == usuarioId && s.RevogadaEm == null && s.ExpiraEm > agora)
            .OrderByDescending(s => s.UltimoUsoEm)
            .Take(100)
            .Select(s => new SessaoAtiva(s.Id, s.Tipo, s.Ip, s.Agente, s.CriadoEm, s.UltimoUsoEm, s.Id == atualId))
            .ToListAsync(cancelamento);
    }

    public async Task EncerrarSessaoAsync(Guid id, CancellationToken cancelamento)
    {
        var usuarioId = sessao.UsuarioId;
        if (!await contexto.Sessoes.AnyAsync(s => s.Id == id && s.UsuarioId == usuarioId, cancelamento))
        {
            throw ErroAplicacao.NaoEncontrado();
        }

        await sessoes.RevogarAsync(id, cancelamento);
    }

    public async Task TrocarSenhaAsync(DadosTrocaSenha dados, CancellationToken cancelamento)
    {
        var usuario = await ConferirSenhaAsync(dados.SenhaAtual, cancelamento);
        var hash = senhas.Gerar(dados.NovaSenha);
        await contexto.Usuarios.Where(u => u.Id == usuario.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.SenhaHash, hash), cancelamento);
        await sessoes.RevogarDoUsuarioAsync(usuario.Id, sessao.Id, cancelamento);
    }

    public async Task ReenviarConfirmacaoAsync(CancellationToken cancelamento)
    {
        var usuario = await UsuarioAsync(cancelamento);
        if (usuario.EmailConfirmadoEm is null)
        {
            await tokens.EnviarConfirmacaoAsync(usuario, cancelamento);
        }
    }

    public async Task<MfaIniciado> IniciarMfaAsync(string senha, CancellationToken cancelamento)
    {
        var usuario = await ConferirSenhaAsync(senha, cancelamento);
        var segredo = Totp.GerarSegredo();
        var protegido = credenciais.ProtegerSegredo(segredo);
        var alterados = await contexto.Usuarios.Where(u => u.Id == usuario.Id && u.MfaAtivadoEm == null)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.MfaSegredo, protegido), cancelamento);
        if (alterados == 0)
        {
            throw ErroAplicacao.Conflito("mfa_ja_ativo", "A verificação em duas etapas já está ativa");
        }

        var texto = Base32.Codificar(segredo);
        var conta = Uri.EscapeDataString($"Moicash:{usuario.Email}");
        return new MfaIniciado(texto, $"otpauth://totp/{conta}?secret={texto}&issuer=Moicash");
    }

    public async Task<MfaAtivado> AtivarMfaAsync(string codigo, CancellationToken cancelamento)
    {
        var usuario = await UsuarioAsync(cancelamento);
        if (usuario.MfaAtivadoEm is not null || !await credenciais.ConsumirTotpAsync(usuario, codigo, cancelamento))
        {
            throw ErroAplicacao.Invalido("mfa_invalido", "Código incorreto ou já utilizado");
        }

        var agora = Agora;
        var codigos = Enumerable.Range(0, QuantidadeCodigos).Select(_ => Segredos.GerarCodigoRecuperacao()).ToList();
        await using var transacao = await contexto.Database.BeginTransactionAsync(cancelamento);
        await contexto.CodigosRecuperacao.Where(c => c.UsuarioId == usuario.Id).ExecuteDeleteAsync(cancelamento);
        contexto.CodigosRecuperacao.AddRange(codigos.Select(c => new CodigoRecuperacao
        {
            Id = Guid.CreateVersion7(),
            UsuarioId = usuario.Id,
            CodigoHash = Segredos.HashCodigoRecuperacao(c),
        }));
        await contexto.SaveChangesAsync(cancelamento);
        await contexto.Usuarios.Where(u => u.Id == usuario.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.MfaAtivadoEm, agora), cancelamento);
        await transacao.CommitAsync(cancelamento);
        return new MfaAtivado(codigos);
    }

    public async Task DesativarMfaAsync(DadosDesativarMfa dados, CancellationToken cancelamento)
    {
        var usuario = await ConferirSenhaAsync(dados.Senha, cancelamento);
        await credenciais.ConferirMfaAsync(usuario, dados.Codigo, cancelamento);
        await contexto.Usuarios.Where(u => u.Id == usuario.Id).ExecuteUpdateAsync(
            u => u.SetProperty(x => x.MfaSegredo, (string?)null).SetProperty(x => x.MfaAtivadoEm, (DateTime?)null),
            cancelamento);
        await contexto.CodigosRecuperacao.Where(c => c.UsuarioId == usuario.Id).ExecuteDeleteAsync(cancelamento);
    }

    private async Task<Usuario> ConferirSenhaAsync(string senha, CancellationToken cancelamento)
    {
        var usuario = await UsuarioAsync(cancelamento);
        await credenciais.ConferirSenhaAsync(usuario, senha, cancelamento);
        return usuario;
    }

    private Task<Usuario> UsuarioAsync(CancellationToken cancelamento)
    {
        var id = sessao.UsuarioId;
        return contexto.Usuarios.AsNoTracking().SingleAsync(u => u.Id == id, cancelamento);
    }
}
