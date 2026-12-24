using System.Linq.Expressions;
using Dados.Mapeamentos;
using Dominio.Acesso;
using Dominio.Anexos;
using Dominio.Avisos;
using Dominio.Cadastros;
using Dominio.Cambios;
using Dominio.Cartoes;
using Dominio.Comum;
using Dominio.Fechamentos;
using Dominio.FiltrosSalvos;
using Dominio.Fiscal;
using Dominio.Importacoes;
using Dominio.Investimentos;
using Dominio.Lancamentos;
using Dominio.Metas;
using Dominio.Negocios;
using Dominio.Planos;
using Dominio.Recibos;
using Dominio.Regras;
using Dominio.Transferencias;
using Dominio.Sincronizacao;
using Dominio.Trabalhos;
using Microsoft.EntityFrameworkCore;

namespace Dados;

public sealed class FinancasContexto(DbContextOptions<FinancasContexto> opcoes, ContextoAtual atual) : DbContext(opcoes)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<Membro> Membros => Set<Membro>();

    public DbSet<Convite> Convites => Set<Convite>();

    public DbSet<Sessao> Sessoes => Set<Sessao>();

    public DbSet<TokenUsuario> TokensUsuario => Set<TokenUsuario>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<CodigoRecuperacao> CodigosRecuperacao => Set<CodigoRecuperacao>();

    public DbSet<Auditoria> Auditorias => Set<Auditoria>();

    public DbSet<SyncOperacao> SyncOperacoes => Set<SyncOperacao>();

    public DbSet<Tag> Tags => Set<Tag>();

    public DbSet<Conta> Contas => Set<Conta>();

    public DbSet<Categoria> Categorias => Set<Categoria>();

    public DbSet<Centro> Centros => Set<Centro>();

    public DbSet<Projeto> Projetos => Set<Projeto>();

    public DbSet<Contato> Contatos => Set<Contato>();

    public DbSet<Cartao> Cartoes => Set<Cartao>();

    public DbSet<Fatura> Faturas => Set<Fatura>();

    public DbSet<Recorrencia> Recorrencias => Set<Recorrencia>();

    public DbSet<Lancamento> Lancamentos => Set<Lancamento>();

    public DbSet<LancamentoItem> LancamentoItens => Set<LancamentoItem>();

    public DbSet<LancamentoTag> LancamentoTags => Set<LancamentoTag>();

    public DbSet<Meta> Metas => Set<Meta>();

    public DbSet<Anexo> Anexos => Set<Anexo>();

    public DbSet<Notificacao> Notificacoes => Set<Notificacao>();

    public DbSet<Preferencia> Preferencias => Set<Preferencia>();

    public DbSet<Importacao> Importacoes => Set<Importacao>();

    public DbSet<TransferenciaProgramada> Transferencias => Set<TransferenciaProgramada>();

    public DbSet<TransferenciaGerada> TransferenciasGeradas => Set<TransferenciaGerada>();

    public DbSet<Fechamento> Fechamentos => Set<Fechamento>();

    public DbSet<RegraClassificacao> Regras => Set<RegraClassificacao>();

    public DbSet<FiltroSalvo> FiltrosSalvos => Set<FiltroSalvo>();

    public DbSet<Plano> Planos => Set<Plano>();

    public DbSet<Assinatura> Assinaturas => Set<Assinatura>();

    public DbSet<Cambio> Cambios => Set<Cambio>();

    public DbSet<Recibo> Recibos => Set<Recibo>();

    public DbSet<AnoCarneLeao> AnosCarneLeao => Set<AnoCarneLeao>();

    public DbSet<Cenario> Cenarios => Set<Cenario>();

    public DbSet<Proposta> Propostas => Set<Proposta>();

    public DbSet<Ativo> Ativos => Set<Ativo>();

    public DbSet<Operacao> Operacoes => Set<Operacao>();

    public DbSet<Cotacao> Cotacoes => Set<Cotacao>();

    public DbSet<AlvoAlocacao> AlvosAlocacao => Set<AlvoAlocacao>();

    public DbSet<IndiceMensal> IndicesMensais => Set<IndiceMensal>();

    public DbSet<TravaTrabalho> TravasTrabalho => Set<TravaTrabalho>();

    private Guid TenantId => atual.TenantId;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Conventions.Add(_ => new ConvencaoNomes());

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        foreach (var tipo in modelBuilder.Model.GetEntityTypes().Select(t => t.ClrType).ToList())
        {
            if (tipo.IsAssignableTo(typeof(IDoTenant)))
            {
                MapearTenant(modelBuilder, tipo);
            }

            if (tipo.IsAssignableTo(typeof(EntidadeTenant)))
            {
                MapearVersao(modelBuilder, tipo);
            }
        }

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FinancasContexto).Assembly);
    }

    private void MapearTenant(ModelBuilder modelo, Type tipo)
    {
        var entidade = modelo.Entity(tipo);
        entidade.HasKey(nameof(IDoTenant.TenantId), nameof(IDoTenant.Id));
        entidade.HasOne(typeof(Tenant)).WithMany().HasForeignKey(nameof(IDoTenant.TenantId)).OnDelete(DeleteBehavior.Restrict);
        var parametro = Expression.Parameter(tipo);
        var doTenant = Expression.Equal(
            Expression.Property(parametro, nameof(IDoTenant.TenantId)),
            Expression.Property(Expression.Constant(this), nameof(TenantId)));
        entidade.HasQueryFilter(Filtros.Tenant, Expression.Lambda(doTenant, parametro));
    }

    private static void MapearVersao(ModelBuilder modelo, Type tipo)
    {
        var entidade = modelo.Entity(tipo);
        entidade.Property(nameof(EntidadeTenant.Rev)).IsConcurrencyToken();
        entidade.HasIndex(nameof(IDoTenant.TenantId), nameof(EntidadeTenant.Rev));
        var parametro = Expression.Parameter(tipo);
        var ativa = Expression.Equal(
            Expression.Property(parametro, nameof(EntidadeTenant.ExcluidoEm)),
            Expression.Constant(null, typeof(DateTime?)));
        entidade.HasQueryFilter(Filtros.Excluidos, Expression.Lambda(ativa, parametro));
    }
}
