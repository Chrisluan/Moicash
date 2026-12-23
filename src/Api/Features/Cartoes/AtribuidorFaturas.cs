using Dados;
using Dominio.Cartoes;
using Dominio.Comum;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Cartoes;

public sealed class AtribuidorFaturas(FinancasContexto contexto)
{
    public async Task AtribuirAsync(
        IReadOnlyList<Lancamento> lancamentos,
        DateOnly? escolhida,
        CancellationToken cancelamento)
    {
        if (lancamentos.Count == 0)
        {
            return;
        }

        var cartao = await CartaoDeAsync(lancamentos[0], cancelamento);
        if (cartao is null)
        {
            RecusarEscolha(escolhida is not null, "fatura_sem_cartao", "Só um lançamento de cartão pode ter fatura");
            foreach (var lancamento in lancamentos)
            {
                lancamento.DefinirFatura(null, false);
            }

            return;
        }

        var parcelada = lancamentos[0].Recorrencia?.Tipo == TipoRecorrencia.Parcelada;
        RecusarEscolha(
            escolhida is not null && lancamentos.Count > 1 && !parcelada,
            "fatura_em_fixa",
            "Em lançamento fixo, escolha a fatura de um por vez");
        var alocacao = await AlocarAsync(cartao, cancelamento);
        if (escolhida is null && !(parcelada && lancamentos.Count > 1))
        {
            Distribuir(cartao, alocacao, lancamentos);
            return;
        }

        var deslocamento = escolhida is { } data
            ? Meses(alocacao.Natural(lancamentos[0]), Cartao.Mes(data))
            : lancamentos.Max(l => Meses(alocacao.Natural(l), alocacao.Automatica(l)));
        foreach (var lancamento in lancamentos)
        {
            var competencia = alocacao.Natural(lancamento).AddMonths(deslocamento);
            if (escolhida is not null)
            {
                alocacao.ExigirEscolhida(lancamento, competencia);
            }

            lancamento.DefinirFatura(Obter(cartao, competencia), escolhida is not null || deslocamento != 0);
        }
    }

    public Task ReatribuirAsync(Lancamento lancamento, CancellationToken cancelamento) =>
        AtribuirAsync([lancamento], lancamento.FaturaManual ? lancamento.Fatura?.Competencia : null, cancelamento);

    public async Task AtribuirEstornoAsync(Lancamento original, Lancamento estorno, CancellationToken cancelamento)
    {
        await AtribuirAsync([estorno], null, cancelamento);
        if (original.Fatura is { } fatura
            && fatura.ContaId != original.ContaId
            && fatura.Competencia >= await UltimaFechadaAsync(fatura.ContaId, cancelamento))
        {
            estorno.DefinirFatura(fatura, true);
        }
    }

    public async Task RedistribuirAsync(Cartao cartao, CancellationToken cancelamento)
    {
        var alocacao = await AlocarAsync(cartao, cancelamento);
        foreach (var fatura in FaturasDe(cartao.Id).Where(f => f.Estado == EstadoFatura.Aberta))
        {
            fatura.Datar(cartao);
        }

        var compras = await contexto.Lancamentos
            .Include(l => l.Recorrencia)
            .Where(l => l.ContaId == cartao.Id && !l.FaturaManual && l.Fatura!.Estado == EstadoFatura.Aberta)
            .ToListAsync(cancelamento);
        Distribuir(cartao, alocacao, compras);
    }

    public async Task ExigirAbertaAsync(Lancamento lancamento, CancellationToken cancelamento)
    {
        if (lancamento.Fatura is { } fatura)
        {
            var cartao = await contexto.Cartoes.SingleAsync(c => c.Id == fatura.ContaId, cancelamento);
            (await AlocarAsync(cartao, cancelamento)).ExigirAberta(lancamento, fatura.Competencia);
        }
    }

    public Fatura Obter(Cartao cartao, DateOnly competencia)
    {
        var fatura = FaturasDe(cartao.Id).SingleOrDefault(f => f.Competencia == competencia);
        if (fatura is null)
        {
            fatura = new Fatura
            {
                TenantId = cartao.TenantId,
                Id = Guid.CreateVersion7(),
                ContaId = cartao.Id,
                Competencia = competencia,
            };
            fatura.Datar(cartao);
            contexto.Faturas.Add(fatura);
        }

        return fatura;
    }

    private static int Meses(DateOnly de, DateOnly ate) => ((ate.Year - de.Year) * 12) + ate.Month - de.Month;

    private static void RecusarEscolha(bool condicao, string codigo, string mensagem)
    {
        if (condicao)
        {
            throw ErroAplicacao.Invalido(codigo, mensagem);
        }
    }

    private void Distribuir(Cartao cartao, AlocacaoFatura alocacao, IEnumerable<Lancamento> lancamentos)
    {
        foreach (var lancamento in lancamentos)
        {
            lancamento.DefinirFatura(Obter(cartao, alocacao.Automatica(lancamento)), false);
        }
    }

    private async Task<Cartao?> CartaoDeAsync(Lancamento lancamento, CancellationToken cancelamento)
    {
        var contas = lancamento.ItensAtivos.Select(i => i.ContaDestinoId).OfType<Guid>().Append(lancamento.ContaId).ToList();
        return await contexto.Cartoes.SingleOrDefaultAsync(c => contas.Contains(c.Id), cancelamento);
    }

    private async Task<AlocacaoFatura> AlocarAsync(Cartao cartao, CancellationToken cancelamento) =>
        new(cartao, await UltimaFechadaAsync(cartao.Id, cancelamento));

    private async Task<DateOnly?> UltimaFechadaAsync(Guid cartaoId, CancellationToken cancelamento)
    {
        await contexto.Faturas.Where(f => f.ContaId == cartaoId).LoadAsync(cancelamento);
        return FaturasDe(cartaoId).Where(f => f.Estado == EstadoFatura.Fechada).Max(f => (DateOnly?)f.Competencia);
    }

    private IEnumerable<Fatura> FaturasDe(Guid cartaoId) => contexto.Faturas.Local.Where(f => f.ContaId == cartaoId);
}
