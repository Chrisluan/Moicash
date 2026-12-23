using Api.Features.Cartoes;
using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Lancamentos;

public sealed class ServicoSituacao(
    FinancasContexto contexto,
    SessaoAtual sessao,
    AcervoLancamentos acervo,
    ValidadorLancamento validador,
    AtribuidorFaturas atribuidor,
    CalendarioTenant calendario,
    TimeProvider relogio)
{
    private DateTime Agora => relogio.GetUtcNow().UtcDateTime;

    public Task<LancamentoResumo> ConfirmarAsync(Guid id, long rev, ConfirmacaoLancamento dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            ValidadorLancamento.ExigirDatas(dados.DataEfetiva);
            var lancamento = await acervo.BuscarParaAlterarAsync(id, rev, cancelamento);
            await ConfirmarAsync(lancamento, dados, cancelamento);
            await contexto.SaveChangesAsync(cancelamento);
            return await acervo.ResumirAsync(id, cancelamento);
        },
        cancelamento);

    public Task<LancamentoResumo> DesconfirmarAsync(Guid id, long rev, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var lancamento = await acervo.BuscarParaAlterarAsync(id, rev, cancelamento);
            lancamento.ExigirEditavel();
            await atribuidor.ExigirAbertaAsync(lancamento, cancelamento);
            lancamento.Efetivar(null, await calendario.HojeAsync(cancelamento), Agora);
            await atribuidor.ReatribuirAsync(lancamento, cancelamento);
            await contexto.SaveChangesAsync(cancelamento);
            return await acervo.ResumirAsync(id, cancelamento);
        },
        cancelamento);

    public Task ConciliarAsync(Guid id, long rev, DadosConciliacao dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var lancamento = await acervo.Completos().SingleOrDefaultAsync(l => l.Id == id, cancelamento);
            if (lancamento is null || !sessao.PodeLerConta(dados.ContaId) || !Envolve(lancamento, dados.ContaId))
            {
                throw ErroAplicacao.NaoEncontrado();
            }

            sessao.ExigirEscritaNaConta(dados.ContaId);
            RevEsperada.Conferir(lancamento, rev);
            lancamento.Conciliar(dados.ContaId, dados.Conciliado ? Agora : null);
            contexto.Tocar(lancamento);
            return await contexto.SaveChangesAsync(cancelamento);
        },
        cancelamento);

    public Task<LancamentoResumo> EstornarAsync(Guid id, long rev, DadosEstorno dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            ValidadorLancamento.ExigirDatas(dados.Data);
            var lancamento = await acervo.BuscarParaAlterarAsync(id, rev, cancelamento);
            var hoje = await calendario.HojeAsync(cancelamento);
            var estornoId = dados.Id is { } informado && informado != Guid.Empty ? informado : Guid.CreateVersion7();
            var estorno = lancamento.Estornar(estornoId, dados.Data ?? hoje, hoje, Agora);
            contexto.Lancamentos.Add(estorno);
            await atribuidor.AtribuirEstornoAsync(lancamento, estorno, cancelamento);
            await contexto.SaveChangesAsync(cancelamento);
            return await acervo.ResumirAsync(estornoId, cancelamento);
        },
        cancelamento);

    public Task ReordenarAsync(DadosOrdem dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var ids = dados.Ids.Distinct().ToList();
            var lancamentos = await acervo.Visiveis().Where(l => ids.Contains(l.Id)).ToListAsync(cancelamento);
            if (lancamentos.Count != ids.Count)
            {
                throw ErroAplicacao.NaoEncontrado();
            }

            if (lancamentos.Select(l => l.Data).Distinct().Count() > 1)
            {
                throw ErroAplicacao.Invalido("dias_diferentes", "Só é possível reordenar lançamentos do mesmo dia");
            }

            foreach (var lancamento in lancamentos)
            {
                sessao.ExigirEscritaNaConta(lancamento.ContaId);
                lancamento.Ordem = ids.IndexOf(lancamento.Id) - ids.Count;
            }

            return await contexto.SaveChangesAsync(cancelamento);
        },
        cancelamento);

    public async Task ConfirmarAsync(Lancamento lancamento, ConfirmacaoLancamento dados, CancellationToken cancelamento)
    {
        lancamento.ExigirEditavel();
        await atribuidor.ExigirAbertaAsync(lancamento, cancelamento);
        if (dados.ValorCentavos is { } valor)
        {
            var modelo = await validador.ValidarAsync(lancamento.ComoModelo().ComValor(valor), lancamento, cancelamento);
            acervo.Aplicar(lancamento, modelo, Agora);
        }

        var hoje = await calendario.HojeAsync(cancelamento);
        var padrao = lancamento.DataPrevista < hoje ? lancamento.DataPrevista : hoje;
        lancamento.Efetivar(dados.DataEfetiva ?? lancamento.DataEfetiva ?? padrao, hoje, Agora);
        await atribuidor.ReatribuirAsync(lancamento, cancelamento);
    }

    private static bool Envolve(Lancamento lancamento, Guid contaId) =>
        lancamento.ContaId == contaId || lancamento.ItensAtivos.Any(i => i.ContaDestinoId == contaId);

    private async Task<T> GravarAsync<T>(Func<Task<T>> acao, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Escrita);
        return await contexto.ComTravaAsync(sessao.Membro.TenantId, acao, cancelamento);
    }
}
