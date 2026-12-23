using Dominio.Cadastros;
using Dominio.Cartoes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dados.Mapeamentos;

public sealed class MapeamentoCartao : IEntityTypeConfiguration<Cartao>
{
    public void Configure(EntityTypeBuilder<Cartao> builder)
    {
        builder.Property(c => c.TipoLimite).ComoTexto();
        builder.Property(c => c.Titular).HasMaxLength(Cartao.TamanhoTitular);
        builder.Property(c => c.Adicionais).ComoJson().HasColumnType("text");
        builder.HasOne(c => c.Conta)
            .WithOne()
            .HasForeignKey<Cartao>(c => new { c.TenantId, c.Id })
            .HasPrincipalKey<Conta>(c => new { c.TenantId, c.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.Referenciar<Cartao, Conta>(c => new { c.TenantId, c.ContaPagamentoId });
    }
}

public sealed class MapeamentoFatura : IEntityTypeConfiguration<Fatura>
{
    public void Configure(EntityTypeBuilder<Fatura> builder)
    {
        builder.Property(f => f.Estado).ComoTexto();
        builder.HasOne<Cartao>()
            .WithMany()
            .HasForeignKey(f => new { f.TenantId, f.ContaId })
            .HasPrincipalKey(c => new { c.TenantId, c.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.TerUnicoEntreAtivos("CompetenciaAtiva", 50, "CONCAT(HEX(conta_id), ':', competencia)");
    }
}
