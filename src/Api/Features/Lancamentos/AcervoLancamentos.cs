using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Comum;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Lancamentos;

public sealed class AcervoLancamentos(
    FinancasContexto contexto,
    ContextoAtual atual,
    SessaoAtual sessao,
    CalendarioTenant calendario,
    ValidadorLancamento validador)
{
    public IQueryable<Lancamento> Completos() =>
        contexto.Lancamentos.Include(l => l.Itens).Include(l => l.Tags).Include(l => l.Recorrencia).Include(l => l.Fatura).Include(l => l.Anexos).AsSplitQuery();

    public IQueryable<Lancamento> Visiveis() =>
        sessao.ContasLegiveis() is { } ids ? Completos().Where(l => ids.Contains(l.ContaId)) : Completos();

    public async Task<LancamentoResumo> ResumirAsync(Guid id, CancellationToken cancelamento)
    {
        var lancamento = await Visiveis().AsNoTracking().SingleOrDefaultAsync(l => l.Id == id, cancelamento)
            ?? throw ErroAplicacao.NaoEncontrado();
        return LancamentoResumo.De(lancamento, await calendario.HojeAsync(cancelamento));
    }

    public async Task<Lancamento> BuscarParaAlterarAsync(Guid id, long rev, CancellationToken cancelamento)
    {
        var lancamento = await Visiveis().SingleOrDefaultAsync(l => l.Id == id, cancelamento)
            ?? throw ErroAplicacao.NaoEncontrado();
        validador.ExigirEscrita(lancamento);
        RevEsperada.Conferir(lancamento, rev);
        return lancamento;
    }

    public void Aplicar(Lancamento lancamento, ModeloLancamento modelo, DateTime agora)
    {
        lancamento.Aplicar(modelo, agora);
        contexto.RemoveRange(lancamento.Tags.Where(t => !modelo.TagIds.Contains(t.TagId)).ToList());
        var atuais = lancamento.Tags.Select(t => t.TagId).ToHashSet();
        lancamento.Tags.AddRange(modelo.TagIds.Where(atuais.Add).Select(tagId => new LancamentoTag
        {
            TenantId = lancamento.TenantId,
            Id = Guid.CreateVersion7(),
            LancamentoId = lancamento.Id,
            TagId = tagId,
        }));
        contexto.Tocar(lancamento);
    }

    public Lancamento Novo(Guid? id, ModeloLancamento modelo, DateTime agora)
    {
        var lancamento = new Lancamento
        {
            TenantId = atual.TenantId,
            Id = id is { } informado && informado != Guid.Empty ? informado : Guid.CreateVersion7(),
        };
        contexto.Lancamentos.Add(lancamento);
        Aplicar(lancamento, modelo, agora);
        return lancamento;
    }
}
