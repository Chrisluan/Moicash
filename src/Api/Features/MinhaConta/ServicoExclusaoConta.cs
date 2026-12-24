using Api.Features.Autenticacao;
using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.MinhaConta;

public sealed partial class ServicoExclusaoConta(
    FinancasContexto contexto,
    SessaoAtual sessao,
    ServicoCredenciais credenciais,
    ServicoSessao sessoes,
    ExclusaoDados exclusao,
    ArmazemAnexos armazem,
    TimeProvider relogio,
    ILogger<ServicoExclusaoConta> log)
{
    public async Task ExcluirAsync(DadosExcluirConta dados, CancellationToken cancelamento)
    {
        var id = sessao.UsuarioId;
        var usuario = await contexto.Usuarios.AsNoTracking().SingleAsync(u => u.Id == id, cancelamento);
        await credenciais.ConferirSenhaAsync(usuario, dados.Senha, cancelamento);
        if (usuario.MfaAtivadoEm is not null)
        {
            await credenciais.ConferirMfaAsync(usuario, dados.Codigo, cancelamento);
        }

        await using var transacao = await contexto.Database.BeginTransactionAsync(cancelamento);
        await exclusao.TravarEspacosAsync(id, cancelamento);
        var espacos = (await exclusao.MembrosDosEspacosAsync(id, cancelamento)).GroupBy(m => m.TenantId).ToList();
        if (espacos.Exists(e => e.Count() > 1 && !e.Any(m => m.UsuarioId != id && m.Papel == Papel.Dono)))
        {
            throw ErroAplicacao.Conflito(
                "espaco_compartilhado", "Você é o único dono de um espaço com outras pessoas. Passe a propriedade ou remova os membros antes");
        }

        var sozinho = espacos.Where(e => e.Count() == 1).Select(e => e.Key).ToList();
        foreach (var espaco in espacos)
        {
            if (sozinho.Contains(espaco.Key))
            {
                await exclusao.ApagarEspacoAsync(espaco.Key, cancelamento);
            }
            else
            {
                await exclusao.SairAsync(espaco.Key, id, relogio.GetUtcNow().UtcDateTime, cancelamento);
            }
        }

        await sessoes.RevogarDoUsuarioAsync(id, null, cancelamento);
        await exclusao.ApagarUsuarioAsync(id, cancelamento);
        await transacao.CommitAsync(cancelamento);
        foreach (var tenantId in sozinho)
        {
            ApagarArquivos(tenantId);
        }

        ContaExcluida(id, sozinho.Count);
    }

    private void ApagarArquivos(Guid tenantId)
    {
        try
        {
            armazem.ApagarTudo(tenantId);
        }
        catch (IOException erro)
        {
            ArquivosMantidos(erro, tenantId);
        }
    }

    [LoggerMessage(LogLevel.Information, "Conta {UsuarioId} excluída com {Espacos} espaços")]
    private partial void ContaExcluida(Guid usuarioId, int espacos);

    [LoggerMessage(LogLevel.Error, "Os anexos do espaço excluído {TenantId} não puderam ser apagados")]
    private partial void ArquivosMantidos(Exception erro, Guid tenantId);
}
