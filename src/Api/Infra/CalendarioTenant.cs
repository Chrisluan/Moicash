using Dados;
using Microsoft.EntityFrameworkCore;

namespace Api.Infra;

public sealed class CalendarioTenant(FinancasContexto contexto, ContextoAtual atual, TimeProvider relogio)
{
    private DateOnly? hoje;

    public async Task<DateOnly> HojeAsync(CancellationToken cancelamento)
    {
        if (hoje is { } conhecido)
        {
            return conhecido;
        }

        var fuso = await contexto.Tenants.Where(t => t.Id == atual.TenantId).Select(t => t.Fuso).SingleAsync(cancelamento);
        var local = TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(fuso));
        hoje = DateOnly.FromDateTime(local.DateTime);
        return hoje.Value;
    }
}
