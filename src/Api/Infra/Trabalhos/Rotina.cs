using Dados;
using Dominio.Comum;

namespace Api.Infra.Trabalhos;

public abstract partial class Rotina(IServiceScopeFactory escopos, TimeProvider relogio, ILogger log)
{
    protected abstract string Nome { get; }

    protected abstract TimeSpan Reserva { get; }

    protected TimeProvider Relogio => relogio;

    public async Task<bool> ExecutarAsync(CancellationToken cancelamento)
    {
        List<Guid> tenants;
        await using (var escopo = escopos.CreateAsyncScope())
        {
            var contexto = escopo.ServiceProvider.GetRequiredService<FinancasContexto>();
            if (!await contexto.ReservarAsync(Nome, relogio.GetUtcNow().UtcDateTime, Reserva, cancelamento))
            {
                return false;
            }

            await PrepararAsync(escopo.ServiceProvider, cancelamento);
            tenants = await TenantsAsync(escopo.ServiceProvider, cancelamento);
        }

        foreach (var tenantId in tenants)
        {
            await TentarNoTenantAsync(tenantId, cancelamento);
        }

        return true;
    }

    protected virtual Task PrepararAsync(IServiceProvider servicos, CancellationToken cancelamento) => Task.CompletedTask;

    protected abstract Task<List<Guid>> TenantsAsync(IServiceProvider servicos, CancellationToken cancelamento);

    protected abstract Task ExecutarNoTenantAsync(IServiceProvider servicos, Guid tenantId, CancellationToken cancelamento);

    private async Task TentarNoTenantAsync(Guid tenantId, CancellationToken cancelamento)
    {
        await using var escopo = escopos.CreateAsyncScope();
        escopo.ServiceProvider.GetRequiredService<ContextoAtual>().DefinirTenant(tenantId);
        try
        {
            await ExecutarNoTenantAsync(escopo.ServiceProvider, tenantId, cancelamento);
        }
        catch (ErroAplicacao erro) when (erro.Codigo == ConsultaPlano.AssinaturaVencida)
        {
            TenantSomenteLeitura(log, Nome, tenantId);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            FalhaNoTenant(log, erro, Nome, tenantId);
        }
    }

    [LoggerMessage(LogLevel.Debug, "Rotina {Rotina} ignorou o tenant {TenantId} com assinatura vencida")]
    private static partial void TenantSomenteLeitura(ILogger log, string rotina, Guid tenantId);

    [LoggerMessage(LogLevel.Error, "Falha na rotina {Rotina} do tenant {TenantId}")]
    private static partial void FalhaNoTenant(ILogger log, Exception erro, string rotina, Guid tenantId);
}
