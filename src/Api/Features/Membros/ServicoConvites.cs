using Api.Infra;
using Api.Infra.Email;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Membros;

public sealed class ServicoConvites(
    FinancasContexto contexto,
    ContextoAtual atual,
    SessaoAtual sessao,
    ConsultasGlobais consultas,
    ServicoSessao sessoes,
    ServicoMembros membros,
    IEnviadorEmail email,
    TimeProvider relogio)
{
    private const int MaximoListado = 200;

    private static readonly TimeSpan Validade = TimeSpan.FromDays(7);

    private DateTime Agora => relogio.GetUtcNow().UtcDateTime;

    public async Task<List<ConviteResumo>> ListarAsync(CancellationToken cancelamento)
    {
        sessao.ExigirAdministrador();
        var agora = Agora;
        return await contexto.Convites
            .Where(c => c.AceitoEm == null && c.ExpiraEm > agora)
            .OrderByDescending(c => c.Id)
            .Take(MaximoListado)
            .Select(c => new ConviteResumo(c.Id, c.Email, c.Papel, c.ExpiraEm))
            .ToListAsync(cancelamento);
    }

    public async Task<ConviteCriado> CriarAsync(DadosConvite dados, CancellationToken cancelamento)
    {
        sessao.ExigirAdministrador();
        if (!Permissoes.PodeAtribuir(sessao.Membro.Papel, dados.Papel))
        {
            throw ErroAplicacao.SemPermissao();
        }

        var endereco = Usuario.NormalizarEmail(dados.Email);
        await ExigirNaoMembroAsync(endereco, cancelamento);
        contexto.Convites.RemoveRange(
            await contexto.Convites.Where(c => c.Email == endereco && c.AceitoEm == null).ToListAsync(cancelamento));
        var token = Segredos.GerarToken();
        var convite = new Convite
        {
            Id = Guid.CreateVersion7(),
            Email = endereco,
            Papel = dados.Papel,
            Permissoes = ServicoMembros.PermissoesDe(dados.Papel, dados.Permissoes),
            Contas = await membros.ContasDeAsync(dados.Papel, dados.Contas, cancelamento),
            TokenHash = Segredos.Hash(token),
            ExpiraEm = Agora + Validade,
        };
        contexto.Convites.Add(convite);
        await contexto.SaveChangesAsync(cancelamento);
        var enviado = await EnviarAsync(convite, token, cancelamento);
        return new ConviteCriado(new(convite.Id, convite.Email, convite.Papel, convite.ExpiraEm), token, enviado);
    }

    public async Task CancelarAsync(Guid id, CancellationToken cancelamento)
    {
        sessao.ExigirAdministrador();
        var convite = await contexto.Convites.SingleOrDefaultAsync(c => c.Id == id && c.AceitoEm == null, cancelamento)
            ?? throw ErroAplicacao.NaoEncontrado();
        contexto.Convites.Remove(convite);
        await contexto.SaveChangesAsync(cancelamento);
    }

    public async Task AceitarAsync(string token, CancellationToken cancelamento)
    {
        var usuarioId = sessao.UsuarioId;
        var encontrado = await consultas.ConviteAsync(Segredos.Hash(token), cancelamento) ?? throw ConviteInvalido();
        var endereco = await contexto.Usuarios.Where(u => u.Id == usuarioId).Select(u => u.Email).SingleAsync(cancelamento);
        if (encontrado.Email != endereco)
        {
            throw new ErroAplicacao(TipoErro.Proibido, "convite_outro_email", "Este convite foi enviado para outro e-mail");
        }

        atual.DefinirTenant(encontrado.TenantId);
        await using var transacao = await contexto.IniciarComTravaAsync(encontrado.TenantId, cancelamento);
        var agora = Agora;
        var convite = await contexto.Convites.SingleOrDefaultAsync(
            c => c.Id == encontrado.Id && c.AceitoEm == null && c.ExpiraEm > agora, cancelamento) ?? throw ConviteInvalido();
        await ExigirNaoMembroAsync(endereco, cancelamento);
        convite.AceitoEm = agora;
        contexto.Membros.Add(new Membro
        {
            Id = Guid.CreateVersion7(),
            UsuarioId = usuarioId,
            Papel = convite.Papel,
            Permissoes = convite.Permissoes,
            Contas = convite.Contas,
        });
        await contexto.SaveChangesAsync(cancelamento);
        await sessoes.SelecionarEspacoAsync(sessao.Id, convite.TenantId, cancelamento);
        await transacao.CommitAsync(cancelamento);
    }

    private static ErroAplicacao ConviteInvalido() =>
        ErroAplicacao.Invalido("convite_invalido", "Este convite expirou ou já foi usado");

    private async Task ExigirNaoMembroAsync(string endereco, CancellationToken cancelamento)
    {
        if (await contexto.Membros.AnyAsync(
            m => contexto.Usuarios.Any(u => u.Id == m.UsuarioId && u.Email == endereco), cancelamento))
        {
            throw ErroAplicacao.Conflito("ja_membro", "Esta pessoa já participa do espaço");
        }
    }

    private async Task<bool> EnviarAsync(Convite convite, string token, CancellationToken cancelamento)
    {
        if (email.UrlApp is not { } url)
        {
            return false;
        }

        var espaco = await contexto.Tenants.Where(t => t.Id == convite.TenantId).Select(t => t.Nome).SingleAsync(cancelamento);
        email.Enfileirar(new MensagemEmail(
            convite.Email,
            "Você recebeu um convite",
            $"Você foi convidado para o espaço {espaco}.\n\nAceite em até 7 dias:\n{url}/convite#{token}"));
        return true;
    }
}
