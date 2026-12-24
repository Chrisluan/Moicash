using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;

namespace Api.Infra;

public sealed class ExclusaoDados(FinancasContexto contexto)
{
    public async Task TravarEspacosAsync(Guid usuarioId, CancellationToken cancelamento)
    {
        var membros = contexto.Membros.IgnoreQueryFilters([Filtros.Tenant]);
        await contexto.Tenants.Where(t => membros.Any(m => m.TenantId == t.Id && m.UsuarioId == usuarioId))
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.Rev, x => x.Rev), cancelamento);
    }

    public Task<List<Membro>> MembrosDosEspacosAsync(Guid usuarioId, CancellationToken cancelamento)
    {
        var membros = contexto.Membros.IgnoreQueryFilters([Filtros.Tenant]).AsNoTracking();
        return membros
            .Where(m => membros.Any(meu => meu.TenantId == m.TenantId && meu.UsuarioId == usuarioId))
            .ToListAsync(cancelamento);
    }

    public async Task SairAsync(Guid tenantId, Guid usuarioId, DateTime agora, CancellationToken cancelamento)
    {
        await contexto.Tenants.Where(t => t.Id == tenantId).ExecuteUpdateAsync(t => t.SetProperty(x => x.Rev, x => x.Rev + 1), cancelamento);
        var rev = await contexto.Tenants.Where(t => t.Id == tenantId).Select(t => t.Rev).SingleAsync(cancelamento);
        await contexto.Membros.IgnoreQueryFilters([Filtros.Tenant])
            .Where(m => m.TenantId == tenantId && m.UsuarioId == usuarioId)
            .ExecuteUpdateAsync(
                m => m.SetProperty(x => x.ExcluidoEm, agora).SetProperty(x => x.AtualizadoEm, agora).SetProperty(x => x.Rev, rev), cancelamento);
    }

    public async Task ApagarEspacoAsync(Guid tenantId, CancellationToken cancelamento)
    {
        var comandos = contexto.Model.GetEntityTypes()
            .Where(t => t.ClrType.IsAssignableTo(typeof(IDoTenant)))
            .Select(t => t.GetTableName()!)
            .Distinct()
            .Select(tabela => $"DELETE FROM `{tabela}` WHERE tenant_id = {{0}}")
            .ToList();
        await contexto.Database.ExecuteSqlRawAsync("SET FOREIGN_KEY_CHECKS = 0", cancelamento);
        try
        {
            foreach (var comando in comandos)
            {
                await contexto.Database.ExecuteSqlRawAsync(comando, [tenantId], cancelamento);
            }
        }
        finally
        {
            await contexto.Database.ExecuteSqlRawAsync("SET FOREIGN_KEY_CHECKS = 1", CancellationToken.None);
        }

        await contexto.Assinaturas.Where(a => a.TenantId == tenantId).ExecuteDeleteAsync(cancelamento);
        await contexto.Sessoes.Where(s => s.TenantId == tenantId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.TenantId, (Guid?)null), cancelamento);
        await contexto.Tenants.Where(t => t.Id == tenantId).ExecuteDeleteAsync(cancelamento);
    }

    public async Task ApagarUsuarioAsync(Guid usuarioId, CancellationToken cancelamento)
    {
        var sessoes = contexto.Sessoes.Where(s => s.UsuarioId == usuarioId);
        await contexto.RefreshTokens.Where(r => sessoes.Any(s => s.Id == r.SessaoId)).ExecuteDeleteAsync(cancelamento);
        await sessoes.ExecuteDeleteAsync(cancelamento);
        await contexto.TokensUsuario.Where(t => t.UsuarioId == usuarioId).ExecuteDeleteAsync(cancelamento);
        await contexto.CodigosRecuperacao.Where(c => c.UsuarioId == usuarioId).ExecuteDeleteAsync(cancelamento);
        var endereco = $"{usuarioId:N}@excluido.invalid";
        await contexto.Usuarios.Where(u => u.Id == usuarioId).ExecuteUpdateAsync(
            u => u.SetProperty(x => x.Email, endereco)
                .SetProperty(x => x.Nome, "Conta excluída")
                .SetProperty(x => x.SenhaHash, string.Empty)
                .SetProperty(x => x.EmailConfirmadoEm, (DateTime?)null)
                .SetProperty(x => x.MfaSegredo, (string?)null)
                .SetProperty(x => x.MfaAtivadoEm, (DateTime?)null),
            cancelamento);
    }
}
