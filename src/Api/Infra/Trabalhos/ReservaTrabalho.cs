using Dados;
using Dominio.Trabalhos;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace Api.Infra.Trabalhos;

public static class ReservaTrabalho
{
    public static async Task<bool> ReservarAsync(
        this FinancasContexto contexto,
        string nome,
        DateTime agora,
        TimeSpan duracao,
        CancellationToken cancelamento)
    {
        await CriarSeFaltarAsync(contexto, nome, cancelamento);
        var ate = agora + duracao;
        return await contexto.TravasTrabalho
            .Where(t => t.Nome == nome && t.BloqueadaAte <= agora)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.BloqueadaAte, ate), cancelamento) == 1;
    }

    private static async Task CriarSeFaltarAsync(FinancasContexto contexto, string nome, CancellationToken cancelamento)
    {
        if (await contexto.TravasTrabalho.AnyAsync(t => t.Nome == nome, cancelamento))
        {
            return;
        }

        try
        {
            contexto.TravasTrabalho.Add(new TravaTrabalho { Nome = nome });
            await contexto.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateException erro) when (erro.InnerException is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry })
        {
            contexto.ChangeTracker.Clear();
        }
    }
}
