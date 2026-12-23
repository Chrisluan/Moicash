using Api.Infra.Seguranca;
using Api.Infra.Trabalhos;
using Dominio.Lancamentos;

namespace Api.Features.Lancamentos;

public sealed class CompletadorSeries(IServiceScopeFactory escopos, TimeProvider relogio, ILogger<CompletadorSeries> log)
    : Rotina(escopos, relogio, log)
{
    protected override string Nome => "series";

    protected override TimeSpan Reserva => TimeSpan.FromMinutes(55);

    protected override Task<List<Guid>> TenantsAsync(IServiceProvider servicos, CancellationToken cancelamento) =>
        servicos.GetRequiredService<ConsultasGlobais>().TenantsComSerieIncompletaAsync(
            DateOnly.FromDateTime(Relogio.GetUtcNow().UtcDateTime).AddMonths(Recorrencia.MesesAFrente), cancelamento);

    protected override Task ExecutarNoTenantAsync(IServiceProvider servicos, Guid tenantId, CancellationToken cancelamento) =>
        servicos.GetRequiredService<GeradorSeries>().CompletarAsync(tenantId, cancelamento);
}
