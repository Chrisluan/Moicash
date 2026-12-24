using Dominio.Acesso;
using Dominio.Anexos;
using Dominio.Avisos;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Dados;

internal static class GuardaPlano
{
    public static async Task ExigirAsync(
        FinancasContexto contexto,
        Guid tenantId,
        List<EntityEntry<EntidadeTenant>> versionadas,
        DateTime agora,
        CancellationToken cancelamento)
    {
        var reguladas = versionadas.Where(e => e.Entity is not (Notificacao or Preferencia or Membro)).ToList();
        var novos = versionadas.Where(e => e.State == EntityState.Added).Select(e => e.Entity).ToList();
        if ((reguladas.Count == 0 && !novos.Exists(e => e is Membro))
            || await contexto.PlanoDoTenantAsync(tenantId, agora, cancelamento) is not { } atual)
        {
            return;
        }

        if (atual.Vencida && reguladas.Count > 0)
        {
            throw ErroAplicacao.Conflito(ConsultaPlano.AssinaturaVencida, "A assinatura venceu. Você ainda pode consultar e exportar os dados");
        }

        var lancamentos = novos.OfType<Lancamento>().Count(ConsultaPlano.ContaNoPlano);
        if (lancamentos > 0
            && lancamentos + await contexto.LancamentosNoMesAsync(tenantId, agora, cancelamento) > atual.Plano.LancamentosMes)
        {
            throw Limite("lancamentos", $"O plano {atual.Plano.Nome} permite {atual.Plano.LancamentosMes} lançamentos novos por mês");
        }

        var bytes = novos.OfType<Anexo>().Sum(a => a.TamanhoBytes);
        if (bytes > 0 && bytes + await contexto.BytesDeAnexosAsync(cancelamento) > atual.Plano.LimiteAnexos())
        {
            throw Limite("anexos", $"O plano {atual.Plano.Nome} permite {atual.Plano.AnexosMb} MB de anexos");
        }

        await ExigirUsuariosAsync(contexto, atual, versionadas, agora, cancelamento);
        await ExigirMoedasAsync(contexto, atual, versionadas, cancelamento);
    }

    private static async Task ExigirUsuariosAsync(
        FinancasContexto contexto,
        PlanoEmUso atual,
        List<EntityEntry<EntidadeTenant>> versionadas,
        DateTime agora,
        CancellationToken cancelamento)
    {
        var convites = versionadas.Where(e => e.Entity is Convite).ToList();
        var saldo = versionadas.Count(e => e.Entity is Membro && e.State == EntityState.Added)
            + convites.Count(e => e.State == EntityState.Added)
            - convites.Count(e => e.State == EntityState.Modified);
        if (saldo > 0 && saldo + await contexto.UsuariosExtrasAsync(agora, cancelamento) > atual.Plano.UsuariosExtras)
        {
            throw Limite("usuarios", $"O plano {atual.Plano.Nome} permite {atual.Plano.UsuariosExtras} usuários além do dono");
        }
    }

    private static async Task ExigirMoedasAsync(
        FinancasContexto contexto,
        PlanoEmUso atual,
        List<EntityEntry<EntidadeTenant>> versionadas,
        CancellationToken cancelamento)
    {
        var novas = versionadas
            .Where(e => e.Entity is Conta { Moeda: not Conta.MoedaPadrao, ExcluidoEm: null }
                && (e.State == EntityState.Added || e.Property(nameof(Conta.Moeda)).IsModified))
            .Select(e => ((Conta)e.Entity).Moeda)
            .ToHashSet(StringComparer.Ordinal);
        if (novas.Count == 0)
        {
            return;
        }

        var existentes = await contexto.MoedasExtrasAsync(cancelamento);
        if (!novas.IsSubsetOf(existentes) && novas.Union(existentes).Count() > atual.Plano.MoedasExtras)
        {
            throw Limite("moedas", $"O plano {atual.Plano.Nome} permite {atual.Plano.MoedasExtras} moedas além do real");
        }
    }

    private static ErroAplicacao Limite(string recurso, string mensagem) =>
        ErroAplicacao.Conflito($"limite_{recurso}", $"{mensagem}. Mude de plano para continuar");
}
