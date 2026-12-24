using Api.Features.Lancamentos;
using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Recibos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Recibos;

public sealed record DadosRecibo(
    string Pagador,
    string Recebedor,
    string Referente,
    string? PagadorDocumento = null,
    string? RecebedorDocumento = null);

public sealed record ReciboResumo(
    Guid Id,
    int Numero,
    Guid LancamentoId,
    DateOnly Data,
    long ValorCentavos,
    string ValorPorExtenso,
    string Pagador,
    string? PagadorDocumento,
    string Recebedor,
    string? RecebedorDocumento,
    string Referente);

public sealed class ServicoRecibos(FinancasContexto contexto, SessaoAtual sessao, AcervoLancamentos acervo)
{
    public async Task<Pagina<ReciboResumo>> ListarAsync(Paginacao paginacao, CancellationToken cancelamento)
    {
        var recibos = await Visiveis()
            .Where(r => paginacao.Cursor == null || r.Id < paginacao.Cursor)
            .OrderByDescending(r => r.Id)
            .Take(paginacao.Limite + 1)
            .ToListAsync(cancelamento);
        return Pagina.Montar(recibos.ConvertAll(Resumir), paginacao.Limite, r => r.Id);
    }

    public async Task<ReciboResumo> ObterAsync(Guid id, CancellationToken cancelamento) =>
        Resumir(await Visiveis().SingleOrDefaultAsync(r => r.Id == id, cancelamento) ?? throw ErroAplicacao.NaoEncontrado());

    public Task<ReciboResumo> EmitirAsync(Guid lancamentoId, DadosRecibo dados, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Escrita);
        return contexto.ComTravaAsync(
            sessao.Membro.TenantId,
            async () =>
            {
                var lancamento = await acervo.Visiveis().SingleOrDefaultAsync(l => l.Id == lancamentoId, cancelamento)
                    ?? throw ErroAplicacao.NaoEncontrado();
                if (lancamento.ConfirmadoEm is null || lancamento.Estornado || lancamento.EstornoDeId is not null || lancamento.ValorCentavos == 0)
                {
                    throw ErroAplicacao.Conflito("recibo_indisponivel", "Só um lançamento confirmado e sem estorno gera recibo");
                }

                if (!await contexto.Contas.AnyAsync(c => c.Id == lancamento.ContaId && c.Moeda == Conta.MoedaPadrao, cancelamento))
                {
                    throw ErroAplicacao.Conflito("recibo_moeda", "O recibo só está disponível para lançamentos em reais");
                }

                var recibo = new Recibo
                {
                    TenantId = lancamento.TenantId,
                    Id = Guid.CreateVersion7(),
                    LancamentoId = lancamentoId,
                    Numero = 1 + (await contexto.Recibos.IgnoreQueryFilters([Filtros.Excluidos]).MaxAsync(r => (int?)r.Numero, cancelamento) ?? 0),
                    Data = lancamento.Data,
                    ValorCentavos = Math.Abs(lancamento.ValorCentavos),
                };
                recibo.Definir(dados.Pagador, dados.PagadorDocumento, dados.Recebedor, dados.RecebedorDocumento, dados.Referente);
                contexto.Recibos.Add(recibo);
                await contexto.SaveChangesAsync(cancelamento);
                return Resumir(recibo);
            },
            cancelamento);
    }

    private static ReciboResumo Resumir(Recibo recibo) => new(
        recibo.Id,
        recibo.Numero,
        recibo.LancamentoId,
        recibo.Data,
        recibo.ValorCentavos,
        Extenso.EmReais(recibo.ValorCentavos),
        recibo.Pagador,
        recibo.PagadorDocumento,
        recibo.Recebedor,
        recibo.RecebedorDocumento,
        recibo.Referente);

    private IQueryable<Recibo> Visiveis()
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        var legiveis = sessao.ContasLegiveis();
        return contexto.Recibos.AsNoTracking().Where(r => legiveis == null
            || contexto.Lancamentos.Any(l => l.Id == r.LancamentoId && legiveis.Contains(l.ContaId)));
    }
}

public static class Endpoints
{
    public static void MapearRecibos(this IEndpointRouteBuilder rotas)
    {
        rotas.MapGet("/recibos", async (
            [AsParameters] Paginacao paginacao,
            ServicoRecibos servico,
            CancellationToken cancelamento) => TypedResults.Ok(await servico.ListarAsync(paginacao, cancelamento))).WithTags("Recibos");
        rotas.MapGet("/recibos/{id:guid}", async (Guid id, ServicoRecibos servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ObterAsync(id, cancelamento))).WithTags("Recibos");
        rotas.MapPost("/lancamentos/{id:guid}/recibos", async (
            Guid id,
            DadosRecibo dados,
            ServicoRecibos servico,
            CancellationToken cancelamento) =>
        {
            var recibo = await servico.EmitirAsync(id, dados, cancelamento);
            return TypedResults.Created($"/api/recibos/{recibo.Id}", recibo);
        }).WithTags("Recibos");
    }
}
