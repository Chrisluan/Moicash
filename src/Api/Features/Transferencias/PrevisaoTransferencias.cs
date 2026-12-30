using Api.Infra;
using Dados;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Transferencias;

public sealed record TransferenciaPrevista(
    Guid Id,
    Guid RegraId,
    string Nome,
    Guid ContaOrigemId,
    Guid ContaDestinoId,
    DateOnly Data,
    DateOnly DataOriginal,
    long ValorCentavos);

/// <summary>
/// Transferências que as regras programadas vão gerar sobre entradas ainda não confirmadas. Nada é gravado:
/// a entrada que já teve a regra aplicada, mesmo que a transferência tenha sido excluída, fica de fora.
/// </summary>
public sealed class PrevisaoTransferencias(
    FinancasContexto contexto,
    ServicoTransferencias regras,
    CalendarioTenant calendario)
{
    public async Task<List<TransferenciaPrevista>> PreverAsync(CancellationToken cancelamento)
    {
        var ativas = await regras.Permitidas().AsNoTracking()
            .Where(r => !r.Arquivada)
            .Where(r => contexto.Contas.Count(c => !c.Arquivada && (c.Id == r.ContaOrigemId || c.Id == r.ContaDestinoId)) == 2)
            .ToListAsync(cancelamento);
        if (ativas.Count == 0)
        {
            return [];
        }

        var origens = ativas.Select(r => r.ContaOrigemId).Distinct().ToList();
        var entradas = await contexto.Lancamentos
            .Where(l => l.ConfirmadoEm == null && !l.Estornado && l.EstornoDeId == null && origens.Contains(l.ContaId))
            .Select(l => new
            {
                l.Id,
                l.ContaId,
                l.DataPrevista,
                Recebido = contexto.LancamentoItens
                    .Where(i => i.LancamentoId == l.Id && i.Tipo == TipoItem.Receita)
                    .Sum(i => (long?)i.ValorCentavos) ?? 0,
            })
            .Where(e => e.Recebido > 0)
            .ToListAsync(cancelamento);
        var ids = entradas.ConvertAll(e => e.Id);
        var aplicadas = (await contexto.TransferenciasGeradas
            .Where(g => ids.Contains(g.EntradaId))
            .Select(g => new { g.EntradaId, g.RegraId })
            .ToListAsync(cancelamento))
            .Select(g => (g.EntradaId, g.RegraId))
            .ToHashSet();
        var hoje = await calendario.HojeAsync(cancelamento);
        return (
            from entrada in entradas
            join regra in ativas on entrada.ContaId equals regra.ContaOrigemId
            where !aplicadas.Contains((entrada.Id, regra.Id))
            let valor = regra.Calcular(entrada.Recebido)
            where valor > 0
            select new TransferenciaPrevista(
                Identificar(entrada.Id, regra.Id),
                regra.Id,
                regra.Nome,
                regra.ContaOrigemId,
                regra.ContaDestinoId,
                entrada.DataPrevista > hoje ? entrada.DataPrevista : hoje,
                entrada.DataPrevista,
                valor)).ToList();
    }

    // Estável entre consultas, para a paginação do extrato, e única por entrada e regra.
    private static Guid Identificar(Guid entradaId, Guid regraId)
    {
        var bytes = entradaId.ToByteArray();
        var outros = regraId.ToByteArray();
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] ^= outros[i];
        }

        return new Guid(bytes);
    }
}
