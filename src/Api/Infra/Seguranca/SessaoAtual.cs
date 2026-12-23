using Dominio.Acesso;
using Dominio.Comum;

namespace Api.Infra.Seguranca;

public sealed class SessaoAtual
{
    private Sessao? sessao;
    private Membro? membro;

    public Guid Id => Sessao.Id;

    public Guid UsuarioId => Sessao.UsuarioId;

    public Membro? MembroOuNulo => membro;

    public Membro Membro => membro
        ?? throw new ErroAplicacao(TipoErro.Proibido, "espaco_nao_selecionado", "Selecione um espaço");

    private Sessao Sessao => sessao
        ?? throw new ErroAplicacao(TipoErro.NaoAutenticado, "nao_autenticado", "Entre para continuar");

    public void Definir(Sessao atual, Membro? membroAtual)
    {
        sessao = atual;
        membro = membroAtual;
    }

    public void AssumirMembro(Membro membroAtual) => membro = membroAtual;

    public NivelAcesso Nivel(Modulo modulo) => Permissoes.Nivel(Membro.Papel, Membro.Permissoes, modulo);

    public void Exigir(Modulo modulo, NivelAcesso minimo)
    {
        if (Nivel(modulo) < minimo)
        {
            throw ErroAplicacao.SemPermissao();
        }
    }

    public bool PodeLerConta(Guid contaId) => Membro.NivelNaConta(contaId) >= NivelAcesso.Leitura;

    public void ExigirEscritaNaConta(Guid contaId)
    {
        if (Membro.NivelNaConta(contaId) < NivelAcesso.Escrita)
        {
            throw ErroAplicacao.SemPermissao();
        }
    }

    public List<Guid>? ContasLegiveis() =>
        Membro.Contas?.Where(c => c.Value >= NivelAcesso.Leitura).Select(c => c.Key).ToList();

    public void ExigirAdministrador()
    {
        if (!Permissoes.Administra(Membro.Papel))
        {
            throw ErroAplicacao.SemPermissao();
        }
    }
}
