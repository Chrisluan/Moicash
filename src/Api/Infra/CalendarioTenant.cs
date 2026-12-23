using Dados;
using Microsoft.EntityFrameworkCore;

namespace Api.Infra;

public sealed class CalendarioTenant(FinancasContexto contexto, ContextoAtual atual, TimeProvider relogio)
{
    private DateTime? agora;

    public async Task<DateOnly> HojeAsync(CancellationToken cancelamento) => DateOnly.FromDateTime(await AgoraAsync(cancelamento));

    public async Task<DateTime> AgoraAsync(CancellationToken cancelamento)
    {
        if (agora is { } conhecido)
        {
            return conhecido;
        }

        var fuso = await contexto.Tenants.Where(t => t.Id == atual.TenantId).Select(t => t.Fuso).SingleAsync(cancelamento);
        agora = TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(fuso)).DateTime;
        return agora.Value;
    }
}
