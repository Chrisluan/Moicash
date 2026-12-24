using Dominio.Acesso;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace Dados;

public sealed class InterceptorTenant(ContextoAtual atual, TimeProvider relogio) : SaveChangesInterceptor
{
    private IDbContextTransaction? transacaoPropria;

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result) =>
        throw new NotSupportedException("Use SaveChangesAsync");

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var contexto = eventData.Context!;
        contexto.ChangeTracker.DetectChanges();
        var doTenant = contexto.ChangeTracker.Entries<IDoTenant>().Where(EstaAlterada).ToList();
        doTenant.ForEach(GarantirTenant);
        var versionadas = contexto.ChangeTracker.Entries<EntidadeTenant>().Where(EstaAlterada).ToList();
        if (versionadas.Count > 0)
        {
            var agora = relogio.GetUtcNow().UtcDateTime;
            versionadas.ForEach(entrada => Carimbar(entrada, agora));
            contexto.AddRange(versionadas.Select(entrada => RegistroAuditoria.Criar(entrada, atual, agora)).OfType<Auditoria>());
            await ReservarRevAsync((FinancasContexto)contexto, versionadas, agora, cancellationToken);
        }

        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        if (transacaoPropria is { } transacao)
        {
            await transacao.CommitAsync(cancellationToken);
            await DescartarAsync();
        }

        return result;
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default) =>
        DescartarAsync();

    public override Task SaveChangesCanceledAsync(DbContextEventData eventData, CancellationToken cancellationToken = default) =>
        DescartarAsync();

    private static bool EstaAlterada(EntityEntry entrada) =>
        entrada.State is EntityState.Added or EntityState.Modified or EntityState.Deleted;

    private void GarantirTenant(EntityEntry<IDoTenant> entrada)
    {
        if (entrada.State == EntityState.Added && entrada.Entity.TenantId == Guid.Empty)
        {
            entrada.Property(e => e.TenantId).CurrentValue = atual.TenantId;
        }

        if (entrada.Entity.TenantId != atual.TenantId)
        {
            throw new InvalidOperationException("Registro pertence a outro tenant");
        }
    }

    private void Carimbar(EntityEntry<EntidadeTenant> entrada, DateTime agora)
    {
        if (entrada.State == EntityState.Deleted)
        {
            entrada.State = EntityState.Unchanged;
            entrada.Entity.ExcluidoEm = agora;
        }

        if (entrada.State == EntityState.Added)
        {
            entrada.Entity.CriadoEm = agora;
            entrada.Entity.CriadoPor = atual.UsuarioId;
        }

        entrada.Entity.AtualizadoEm = agora;
        entrada.DetectChanges();
    }

    private async Task ReservarRevAsync(
        FinancasContexto contexto,
        List<EntityEntry<EntidadeTenant>> versionadas,
        DateTime agora,
        CancellationToken cancelamento)
    {
        try
        {
            if (contexto.Database.CurrentTransaction is null)
            {
                transacaoPropria = await contexto.Database.BeginTransactionAsync(cancelamento);
            }

            var tenant = contexto.Set<Tenant>().Where(t => t.Id == atual.TenantId);
            var quantidade = versionadas.Count;
            await tenant.ExecuteUpdateAsync(t => t.SetProperty(x => x.Rev, x => x.Rev + quantidade), cancelamento);
            await GuardaFechamento.ExigirAbertoAsync(contexto, cancelamento);
            await GuardaPlano.ExigirAsync(contexto, atual.TenantId, versionadas, agora, cancelamento);
            var ultima = await tenant.Select(t => t.Rev).SingleAsync(cancelamento);
            for (var i = 0; i < quantidade; i++)
            {
                versionadas[i].Entity.Rev = ultima - quantidade + i + 1;
            }

            contexto.ChangeTracker.DetectChanges();
        }
        catch
        {
            await DescartarAsync();
            throw;
        }
    }

    private async Task DescartarAsync()
    {
        if (transacaoPropria is { } transacao)
        {
            transacaoPropria = null;
            await transacao.DisposeAsync();
        }
    }
}
