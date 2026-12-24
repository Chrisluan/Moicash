using Dominio.Acesso;
using Dominio.Cambios;
using Dominio.Fiscal;
using Dominio.Lancamentos;
using Dominio.Planos;
using Dominio.Recibos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dados.Mapeamentos;

public sealed class MapeamentoPlano : IEntityTypeConfiguration<Plano>
{
    public void Configure(EntityTypeBuilder<Plano> builder)
    {
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Nome).HasMaxLength(Tamanhos.Nome);
        builder.HasData(
            Inicial(1, "Básico", 100, 0, 0, 0),
            Inicial(2, "Pessoal", 250, 50, 0, 0),
            Inicial(3, "Plus", 500, 75, 1, 1),
            Inicial(4, "Família", 1000, 100, 3, 3),
            Inicial(5, "Empresarial", 1000, 100, 2, 1));
    }

    private static Plano Inicial(int ordem, string nome, int lancamentos, int anexos, int usuarios, int moedas) => new()
    {
        Id = new Guid($"01900000-0000-7000-8000-00000000000{ordem}"),
        Nome = nome,
        LancamentosMes = lancamentos,
        AnexosMb = anexos,
        UsuariosExtras = usuarios,
        MoedasExtras = moedas,
        Ordem = ordem,
    };
}

public sealed class MapeamentoAssinatura : IEntityTypeConfiguration<Assinatura>
{
    public void Configure(EntityTypeBuilder<Assinatura> builder)
    {
        builder.HasKey(a => a.TenantId);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(a => a.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Plano>().WithMany().HasForeignKey(a => a.PlanoId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MapeamentoCambio : IEntityTypeConfiguration<Cambio>
{
    public void Configure(EntityTypeBuilder<Cambio> builder)
    {
        builder.Property(c => c.Moeda).HasMaxLength(3);
        builder.Property(c => c.Valor).HasPrecision(28, 10);
        builder.HasIndex(c => new { c.TenantId, c.Moeda, c.Data });
    }
}

public sealed class MapeamentoRecibo : IEntityTypeConfiguration<Recibo>
{
    public void Configure(EntityTypeBuilder<Recibo> builder)
    {
        builder.Property(r => r.Pagador).HasMaxLength(Recibo.TamanhoNome);
        builder.Property(r => r.PagadorDocumento).HasMaxLength(14);
        builder.Property(r => r.Recebedor).HasMaxLength(Recibo.TamanhoNome);
        builder.Property(r => r.RecebedorDocumento).HasMaxLength(14);
        builder.Property(r => r.Referente).HasMaxLength(Recibo.TamanhoReferente);
        builder.HasIndex(r => new { r.TenantId, r.Numero }).IsUnique();
        builder.Referenciar<Recibo, Lancamento>(r => new { r.TenantId, r.LancamentoId });
    }
}

public sealed class MapeamentoAnoCarneLeao : IEntityTypeConfiguration<AnoCarneLeao>
{
    public void Configure(EntityTypeBuilder<AnoCarneLeao> builder) => builder.HasIndex(a => new { a.TenantId, a.Ano }).IsUnique();
}
