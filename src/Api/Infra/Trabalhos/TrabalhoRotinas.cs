namespace Api.Infra.Trabalhos;

public sealed partial class TrabalhoRotinas(IEnumerable<Rotina> rotinas, ILogger<TrabalhoRotinas> log) : BackgroundService
{
    private static readonly TimeSpan EsperaInicial = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(EsperaInicial, stoppingToken);
            using var temporizador = new PeriodicTimer(Intervalo);
            do
            {
                foreach (var rotina in rotinas)
                {
                    await TentarAsync(rotina, stoppingToken);
                }
            }
            while (await temporizador.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            Encerrado();
        }
    }

    private async Task TentarAsync(Rotina rotina, CancellationToken cancelamento)
    {
        try
        {
            await rotina.ExecutarAsync(cancelamento);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            Falhou(erro, rotina.GetType().Name);
        }
    }

    [LoggerMessage(LogLevel.Error, "Falha na rotina {Rotina}")]
    private partial void Falhou(Exception erro, string rotina);

    [LoggerMessage(LogLevel.Information, "Rotinas encerradas")]
    private partial void Encerrado();
}
