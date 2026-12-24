using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Lancamentos;
using Dominio.Planos;
using Microsoft.EntityFrameworkCore;

namespace Dados;

public sealed record PlanoEmUso(Plano Plano, DateOnly? VenceEm, bool Vencida);

public static class ConsultaPlano
{
    public const string AssinaturaVencida = "assinatura_vencida";

    private const long Megabyte = 1024 * 1024;

    public static long LimiteAnexos(this Plano plano) => plano.AnexosMb * Megabyte;

    public static async Task<PlanoEmUso?> PlanoDoTenantAsync(
        this FinancasContexto contexto,
        Guid tenantId,
        DateTime agora,
        CancellationToken cancelamento)
    {
        var assinado = await contexto.Assinaturas.AsNoTracking()
            .Where(a => a.TenantId == tenantId)
            .Join(contexto.Planos, a => a.PlanoId, p => p.Id, (a, p) => new { Assinatura = a, Plano = p })
            .SingleOrDefaultAsync(cancelamento);
        if (assinado is null)
        {
            var padrao = await contexto.Planos.AsNoTracking().Where(p => p.Padrao).OrderBy(p => p.Ordem).FirstOrDefaultAsync(cancelamento);
            return padrao is null ? null : new PlanoEmUso(padrao, null, false);
        }

        var hoje = DateOnly.FromDateTime(NoFuso(agora, await FusoAsync(contexto, tenantId, cancelamento)));
        return new PlanoEmUso(assinado.Plano, assinado.Assinatura.VenceEm, assinado.Assinatura.Vencida(hoje));
    }

    public static async Task<int> LancamentosNoMesAsync(
        this FinancasContexto contexto,
        Guid tenantId,
        DateTime agora,
        CancellationToken cancelamento)
    {
        var fuso = await FusoAsync(contexto, tenantId, cancelamento);
        var local = NoFuso(agora, fuso);
        var inicio = TimeZoneInfo.ConvertTimeToUtc(new DateTime(local.Year, local.Month, 1, 0, 0, 0, DateTimeKind.Unspecified), fuso);
        return await contexto.Lancamentos.CountAsync(
            l => l.CriadoEm >= inicio && l.EstornoDeId == null && (l.RecorrenciaId == null || l.Seq == 1), cancelamento);
    }

    public static bool ContaNoPlano(Lancamento lancamento) =>
        lancamento is { EstornoDeId: null } and ({ RecorrenciaId: null } or { Seq: 1 });

    public static Task<long> BytesDeAnexosAsync(this FinancasContexto contexto, CancellationToken cancelamento) =>
        contexto.Anexos.SumAsync(a => a.TamanhoBytes, cancelamento);

    public static async Task<int> UsuariosExtrasAsync(this FinancasContexto contexto, DateTime agora, CancellationToken cancelamento) =>
        await contexto.Membros.CountAsync(cancelamento)
        + await contexto.Convites.CountAsync(c => c.AceitoEm == null && c.ExpiraEm > agora, cancelamento)
        - 1;

    public static Task<List<string>> MoedasExtrasAsync(this FinancasContexto contexto, CancellationToken cancelamento) =>
        contexto.Contas.Where(c => c.Moeda != Conta.MoedaPadrao).Select(c => c.Moeda).Distinct().ToListAsync(cancelamento);

    private static DateTime NoFuso(DateTime agora, TimeZoneInfo fuso) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(agora, DateTimeKind.Utc), fuso);

    private static async Task<TimeZoneInfo> FusoAsync(FinancasContexto contexto, Guid tenantId, CancellationToken cancelamento) =>
        TimeZoneInfo.FindSystemTimeZoneById(
            await contexto.Tenants.Where(t => t.Id == tenantId).Select(t => t.Fuso).SingleAsync(cancelamento));
}
