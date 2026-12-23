using Dados;
using Microsoft.EntityFrameworkCore;

namespace Api.Infra;

public static partial class Migrador
{
    public const string Comando = "migrar";

    public static async Task<int> ExecutarAsync(IServiceProvider servicos)
    {
        await using var escopo = servicos.CreateAsyncScope();
        var log = escopo.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(Migrador));
        try
        {
            await escopo.ServiceProvider.GetRequiredService<FinancasContexto>().Database.MigrateAsync();
            RegistrarSucesso(log);
            return 0;
        }
        catch (Exception erro)
        {
            RegistrarFalha(log, erro);
            return 1;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Migrações aplicadas")]
    private static partial void RegistrarSucesso(ILogger log);

    [LoggerMessage(Level = LogLevel.Error, Message = "Falha ao aplicar migrações")]
    private static partial void RegistrarFalha(ILogger log, Exception erro);
}
