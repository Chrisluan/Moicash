using Dados;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Api.Infra;

public static class TravaTenant
{
    public static async Task<IDbContextTransaction> IniciarComTravaAsync(
        this FinancasContexto contexto,
        Guid tenantId,
        CancellationToken cancelamento)
    {
        var transacao = await contexto.Database.BeginTransactionAsync(cancelamento);
        await contexto.Tenants.Where(t => t.Id == tenantId)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.Rev, x => x.Rev), cancelamento);
        return transacao;
    }

    public static async Task<T> ComTravaAsync<T>(
        this FinancasContexto contexto,
        Guid tenantId,
        Func<Task<T>> acao,
        CancellationToken cancelamento)
    {
        if (contexto.Database.CurrentTransaction is not null)
        {
            return await acao();
        }

        await using var transacao = await contexto.IniciarComTravaAsync(tenantId, cancelamento);
        var resultado = await acao();
        await transacao.CommitAsync(cancelamento);
        return resultado;
    }

    public static void Tocar(this FinancasContexto contexto, EntidadeTenant entidade)
    {
        var entrada = contexto.Entry(entidade);
        if (entrada.State != EntityState.Added)
        {
            entrada.Property(nameof(EntidadeTenant.AtualizadoEm)).IsModified = true;
        }
    }
}
