using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Membros;

public sealed class ServicoMembros(FinancasContexto contexto, SessaoAtual sessao)
{
    public async Task<Pagina<MembroResumo>> ListarAsync(Paginacao paginacao, CancellationToken cancelamento)
    {
        sessao.ExigirAdministrador();
        var itens = await Resumos()
            .Where(m => paginacao.Cursor == null || m.Membro.Id > paginacao.Cursor)
            .OrderBy(m => m.Membro.Id)
            .Take(paginacao.Limite + 1)
            .ToListAsync(cancelamento);
        return Pagina.Montar(itens.ConvertAll(Resumir), paginacao.Limite, m => m.Id);
    }

    public async Task<MembroResumo> AlterarAsync(Guid id, long rev, DadosMembro dados, CancellationToken cancelamento)
    {
        sessao.ExigirAdministrador();
        await using var transacao = await contexto.IniciarComTravaAsync(sessao.Membro.TenantId, cancelamento);
        var membro = await ObterAsync(id, cancelamento);
        ExigirAtribuicao(membro.Papel);
        ExigirAtribuicao(dados.Papel);
        RevEsperada.Conferir(membro, rev);
        if (dados.Papel != Papel.Dono)
        {
            await ExigirOutroDonoAsync(membro, cancelamento);
        }

        membro.Papel = dados.Papel;
        membro.Permissoes = PermissoesDe(dados.Papel, dados.Permissoes);
        membro.Contas = await ContasDeAsync(dados.Papel, dados.Contas, cancelamento);
        membro.PermissaoVersao++;
        await contexto.SaveChangesAsync(cancelamento);
        var resumo = await Resumos().SingleAsync(m => m.Membro.Id == id, cancelamento);
        await transacao.CommitAsync(cancelamento);
        return Resumir(resumo);
    }

    public async Task RemoverAsync(Guid id, long rev, CancellationToken cancelamento)
    {
        await using var transacao = await contexto.IniciarComTravaAsync(sessao.Membro.TenantId, cancelamento);
        if (id != sessao.Membro.Id)
        {
            sessao.ExigirAdministrador();
        }

        var membro = await ObterAsync(id, cancelamento);
        if (id != sessao.Membro.Id)
        {
            ExigirAtribuicao(membro.Papel);
        }

        RevEsperada.Conferir(membro, rev);
        await ExigirOutroDonoAsync(membro, cancelamento);
        contexto.Membros.Remove(membro);
        await contexto.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
    }

    public static Dictionary<Modulo, NivelAcesso> PermissoesDe(Papel papel, Dictionary<Modulo, NivelAcesso>? permissoes) =>
        papel == Papel.Personalizado ? new(permissoes ?? []) : [];

    public async Task<Dictionary<Guid, NivelAcesso>?> ContasDeAsync(
        Papel papel,
        Dictionary<Guid, NivelAcesso>? contas,
        CancellationToken cancelamento)
    {
        if (papel != Papel.Personalizado || contas is null)
        {
            return null;
        }

        var ids = contas.Keys.ToList();
        return await contexto.Contas.CountAsync(c => ids.Contains(c.Id), cancelamento) == ids.Count
            ? new(contas)
            : throw ErroAplicacao.Invalido("referencia_invalida", "Conta não encontrada neste espaço");
    }

    private static MembroResumo Resumir(MembroComUsuario item) => new(
        item.Membro.Id,
        item.Membro.Rev,
        item.Membro.UsuarioId,
        item.Usuario.Nome,
        item.Usuario.Email,
        item.Membro.Papel,
        item.Membro.Permissoes,
        item.Membro.Contas);

    private IQueryable<MembroComUsuario> Resumos() =>
        contexto.Membros.AsNoTracking().Join(
            contexto.Usuarios, m => m.UsuarioId, u => u.Id, (m, u) => new MembroComUsuario { Membro = m, Usuario = u });

    private async Task<Membro> ObterAsync(Guid id, CancellationToken cancelamento) =>
        await contexto.Membros.SingleOrDefaultAsync(m => m.Id == id, cancelamento) ?? throw ErroAplicacao.NaoEncontrado();

    private void ExigirAtribuicao(Papel papel)
    {
        if (!Permissoes.PodeAtribuir(sessao.Membro.Papel, papel))
        {
            throw ErroAplicacao.SemPermissao();
        }
    }

    private async Task ExigirOutroDonoAsync(Membro membro, CancellationToken cancelamento)
    {
        if (membro.Papel == Papel.Dono
            && !await contexto.Membros.AnyAsync(m => m.Papel == Papel.Dono && m.Id != membro.Id, cancelamento))
        {
            throw ErroAplicacao.Conflito("ultimo_dono", "O espaço precisa ter pelo menos um dono");
        }
    }

    private sealed class MembroComUsuario
    {
        public required Membro Membro { get; init; }

        public required Usuario Usuario { get; init; }
    }
}
