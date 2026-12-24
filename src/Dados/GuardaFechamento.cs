using System.Globalization;
using Dominio.Comum;
using Dominio.Fechamentos;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Dados;

internal static class GuardaFechamento
{
    private static readonly string[] DoLancamento =
    [
        nameof(Lancamento.ContaId),
        nameof(Lancamento.ValorCentavos),
        nameof(Lancamento.DataPrevista),
        nameof(Lancamento.DataEfetiva),
        nameof(Lancamento.DataCompetencia),
        nameof(Lancamento.Descricao),
        nameof(Lancamento.ContatoId),
        nameof(Lancamento.FormaPagamento),
        nameof(Lancamento.Observacao),
        nameof(Lancamento.ExcluidoEm),
    ];

    private static readonly string[] DoItem =
    [
        nameof(LancamentoItem.Tipo),
        nameof(LancamentoItem.ValorCentavos),
        nameof(LancamentoItem.CategoriaId),
        nameof(LancamentoItem.CentroId),
        nameof(LancamentoItem.ProjetoId),
        nameof(LancamentoItem.ContaDestinoId),
        nameof(LancamentoItem.ValorDestinoCentavos),
        nameof(LancamentoItem.ExcluidoEm),
    ];

    public static async Task ExigirAbertoAsync(DbContext contexto, CancellationToken cancelamento)
    {
        var comItens = contexto.ChangeTracker.Entries<LancamentoItem>()
            .Where(e => Mudou(e, DoItem))
            .Select(e => e.Entity.LancamentoId)
            .ToHashSet();
        var alterados = contexto.ChangeTracker.Entries<Lancamento>()
            .Where(e => Mudou(e, DoLancamento) || comItens.Contains(e.Entity.Id))
            .ToList();
        if (alterados.Count == 0)
        {
            return;
        }

        var ate = await contexto.Set<Fechamento>().AsNoTracking().Select(f => f.Ate).SingleOrDefaultAsync(cancelamento);
        if (ate is { } limite && alterados.Exists(e => EstaFechado(e, limite)))
        {
            var data = limite.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            throw ErroAplicacao.Conflito("periodo_fechado", $"O caixa está fechado até {data}. Use uma data depois disso ou reabra o caixa");
        }
    }

    private static bool Mudou(EntityEntry entrada, string[] campos) => entrada.State switch
    {
        EntityState.Added or EntityState.Deleted => true,
        EntityState.Modified => campos.Any(c => entrada.Property(c) is { IsModified: true } p && !Equals(p.OriginalValue, p.CurrentValue)),
        _ => false,
    };

    private static bool EstaFechado(EntityEntry<Lancamento> entrada, DateOnly limite)
    {
        if (entrada.Entity.Data <= limite)
        {
            return true;
        }

        return entrada.State != EntityState.Added
            && entrada.Property(l => l.ConfirmadoEm).OriginalValue is not null
            && (entrada.Property(l => l.DataEfetiva).OriginalValue ?? entrada.Property(l => l.DataPrevista).OriginalValue) <= limite;
    }
}
