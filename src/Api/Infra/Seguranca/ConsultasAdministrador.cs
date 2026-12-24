using Dados;
using Dominio.Acesso;
using Dominio.Planos;
using Microsoft.EntityFrameworkCore;

namespace Api.Infra.Seguranca;

public sealed record EspacoAdministrado(
    Guid Id,
    string Nome,
    TipoTenant Tipo,
    DateTime CriadoEm,
    Guid? PlanoId,
    DateOnly? VenceEm,
    int Membros,
    int Lancamentos,
    long AnexosBytes);

public sealed class ConsultasAdministrador(FinancasContexto contexto)
{
    public Task<List<EspacoAdministrado>> EspacosAsync(string? busca, Guid? cursor, int limite, CancellationToken cancelamento)
    {
        var membros = contexto.Membros.IgnoreQueryFilters([Filtros.Tenant]);
        var lancamentos = contexto.Lancamentos.IgnoreQueryFilters([Filtros.Tenant]);
        var anexos = contexto.Anexos.IgnoreQueryFilters([Filtros.Tenant]);
        return contexto.Tenants.AsNoTracking()
            .Where(t => busca == null || t.Nome.Contains(busca) || membros.Any(
                m => m.TenantId == t.Id && contexto.Usuarios.Any(u => u.Id == m.UsuarioId && u.Email.Contains(busca))))
            .Where(t => cursor == null || t.Id < cursor)
            .OrderByDescending(t => t.Id)
            .Take(limite)
            .Select(t => new EspacoAdministrado(
                t.Id,
                t.Nome,
                t.Tipo,
                t.CriadoEm,
                contexto.Assinaturas.Where(a => a.TenantId == t.Id).Select(a => (Guid?)a.PlanoId).FirstOrDefault(),
                contexto.Assinaturas.Where(a => a.TenantId == t.Id).Select(a => a.VenceEm).FirstOrDefault(),
                membros.Count(m => m.TenantId == t.Id),
                lancamentos.Count(l => l.TenantId == t.Id),
                anexos.Where(a => a.TenantId == t.Id).Sum(a => a.TamanhoBytes)))
            .ToListAsync(cancelamento);
    }

    public Task<Assinatura?> AssinaturaAsync(Guid tenantId, CancellationToken cancelamento) =>
        contexto.Assinaturas.SingleOrDefaultAsync(a => a.TenantId == tenantId, cancelamento);
}
