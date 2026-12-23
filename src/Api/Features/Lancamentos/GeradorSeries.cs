using Api.Features.Cartoes;
using Api.Infra;
using Dados;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Lancamentos;

public sealed class GeradorSeries(
    FinancasContexto contexto,
    AcervoLancamentos acervo,
    AtribuidorFaturas atribuidor,
    CalendarioTenant calendario,
    TimeProvider relogio)
{
    private const int MaximoPorVez = 20;

    public List<Lancamento> Gerar(Recorrencia serie, ModeloLancamento modelo, DateOnly hoje, Guid? primeiroId = null)
    {
        var agora = relogio.GetUtcNow().UtcDateTime;
        var gerados = new List<Lancamento>();
        foreach (var seq in serie.Avancar(hoje))
        {
            var conteudo = serie.Parcelas is { } parcelas ? modelo.Parcela(seq, parcelas) : modelo;
            var lancamento = acervo.Novo(gerados.Count == 0 ? primeiroId : null, conteudo, agora);
            lancamento.RecorrenciaId = serie.Id;
            lancamento.Recorrencia = serie;
            lancamento.Seq = seq;
            lancamento.Datar(serie.DataDe(seq), serie.CompetenciaDe(seq));
            gerados.Add(lancamento);
        }

        return gerados;
    }

    public async Task CompletarAsync(Guid tenantId, CancellationToken cancelamento)
    {
        var hoje = await calendario.HojeAsync(cancelamento);
        var limite = hoje.AddMonths(Recorrencia.MesesAFrente);
        int quantidade;
        do
        {
            contexto.ChangeTracker.Clear();
            quantidade = await contexto.ComTravaAsync(tenantId, () => CompletarParteAsync(hoje, limite, cancelamento), cancelamento);
        }
        while (quantidade == MaximoPorVez);
    }

    private async Task<int> CompletarParteAsync(DateOnly hoje, DateOnly limite, CancellationToken cancelamento)
    {
        var series = await contexto.Recorrencias
            .Where(r => r.Tipo == TipoRecorrencia.Fixa && !r.Encerrada && r.ProximaData <= limite)
            .OrderBy(r => r.Id)
            .Take(MaximoPorVez)
            .ToListAsync(cancelamento);
        foreach (var serie in series)
        {
            await atribuidor.AtribuirAsync(Gerar(serie, serie.Modelo!, hoje), null, cancelamento);
        }

        await contexto.SaveChangesAsync(cancelamento);
        return series.Count;
    }
}
