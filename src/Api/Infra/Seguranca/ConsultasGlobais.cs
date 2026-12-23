using Dados;
using Dominio.Acesso;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Infra.Seguranca;

public sealed record EspacoDoUsuario(Guid Id, string Nome, TipoTenant Tipo, Papel Papel);

public sealed class ConsultasGlobais(FinancasContexto contexto)
{
    public Task<Membro?> MembroAsync(Guid tenantId, Guid usuarioId, CancellationToken cancelamento) =>
        MembrosDoUsuario(usuarioId).SingleOrDefaultAsync(m => m.TenantId == tenantId, cancelamento);

    public Task<List<EspacoDoUsuario>> EspacosAsync(Guid usuarioId, CancellationToken cancelamento) =>
        MembrosDoUsuario(usuarioId)
            .Join(contexto.Tenants, m => m.TenantId, t => t.Id, (m, t) => new { m.Papel, Tenant = t })
            .OrderBy(x => x.Tenant.CriadoEm)
            .Select(x => new EspacoDoUsuario(x.Tenant.Id, x.Tenant.Nome, x.Tenant.Tipo, x.Papel))
            .ToListAsync(cancelamento);

    public Task<Convite?> ConviteAsync(byte[] tokenHash, CancellationToken cancelamento) =>
        contexto.Convites
            .IgnoreQueryFilters([Filtros.Tenant])
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.TokenHash == tokenHash, cancelamento);

    public Task<List<Guid>> TenantsComSerieIncompletaAsync(DateOnly limite, CancellationToken cancelamento) =>
        contexto.Recorrencias
            .IgnoreQueryFilters([Filtros.Tenant])
            .Where(r => r.Tipo == TipoRecorrencia.Fixa && !r.Encerrada && r.ProximaData <= limite)
            .Select(r => r.TenantId)
            .Distinct()
            .ToListAsync(cancelamento);

    public Task<List<Guid>> TenantsComAnexoSemLancamentoAsync(CancellationToken cancelamento)
    {
        var lancamentos = contexto.Lancamentos.IgnoreQueryFilters([Filtros.Tenant]);
        return contexto.Anexos
            .IgnoreQueryFilters([Filtros.Tenant])
            .Where(a => !lancamentos.Any(l => l.TenantId == a.TenantId && l.Id == a.LancamentoId))
            .Select(a => a.TenantId)
            .Distinct()
            .ToListAsync(cancelamento);
    }

    public Task<List<Guid>> TenantsComVencimentoAsync(DateOnly limite, CancellationToken cancelamento) =>
        contexto.Lancamentos
            .IgnoreQueryFilters([Filtros.Tenant])
            .Where(l => l.ConfirmadoEm == null && l.Data <= limite)
            .Select(l => l.TenantId)
            .Union(contexto.Cartoes.IgnoreQueryFilters([Filtros.Tenant]).Where(c => c.ContaPagamentoId != null).Select(c => c.TenantId))
            .ToListAsync(cancelamento);

    private IQueryable<Membro> MembrosDoUsuario(Guid usuarioId) =>
        contexto.Membros.IgnoreQueryFilters([Filtros.Tenant]).AsNoTracking().Where(m => m.UsuarioId == usuarioId);
}
