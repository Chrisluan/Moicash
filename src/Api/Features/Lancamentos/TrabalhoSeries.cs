using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Lancamentos;

namespace Api.Features.Lancamentos;

public sealed partial class CompletadorSeries(
    IServiceScopeFactory escopos,
    TimeProvider relogio,
    ILogger<CompletadorSeries> log)
{
    private const string Nome = "series";

    private static readonly TimeSpan Reserva = TimeSpan.FromMinutes(30);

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

            var limite = DateOnly.FromDateTime(relogio.GetUtcNow().UtcDateTime).AddMonths(Recorrencia.MesesAFrente);
            var consultas = escopo.ServiceProvider.GetRequiredService<ConsultasGlobais>();
            tenants = await consultas.TenantsComSerieIncompletaAsync(limite, cancelamento);
        }

        foreach (var tenantId in tenants)
        {
            await CompletarAsync(tenantId, cancelamento);
        }

        return true;
    }

    private async Task CompletarAsync(Guid tenantId, CancellationToken cancelamento)
    {
        await using var escopo = escopos.CreateAsyncScope();
        escopo.ServiceProvider.GetRequiredService<ContextoAtual>().DefinirTenant(tenantId);
        try
        {
            await escopo.ServiceProvider.GetRequiredService<GeradorSeries>().CompletarAsync(tenantId, cancelamento);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            FalhaNoTenant(erro, tenantId);
        }
    }

    [LoggerMessage(LogLevel.Error, "Falha ao completar séries do tenant {TenantId}")]
    private partial void FalhaNoTenant(Exception erro, Guid tenantId);
}

public sealed partial class TrabalhoSeries(CompletadorSeries completador, ILogger<TrabalhoSeries> log) : BackgroundService
{
    private static readonly TimeSpan EsperaInicial = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Intervalo = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(EsperaInicial, stoppingToken);
            using var temporizador = new PeriodicTimer(Intervalo);
            do
            {
                await TentarAsync(stoppingToken);
            }
            while (await temporizador.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            Encerrado();
        }
    }

    private async Task TentarAsync(CancellationToken cancelamento)
    {
        try
        {
            await completador.ExecutarAsync(cancelamento);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            Falhou(erro);
        }
    }

    [LoggerMessage(LogLevel.Error, "Falha ao completar séries")]
    private partial void Falhou(Exception erro);

    [LoggerMessage(LogLevel.Information, "Trabalho de séries encerrado")]
    private partial void Encerrado();
}
