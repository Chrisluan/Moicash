using Dominio.Cadastros;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dados.Mapeamentos;

public sealed class MapeamentoRecorrencia : IEntityTypeConfiguration<Recorrencia>
{
    public void Configure(EntityTypeBuilder<Recorrencia> builder)
    {
        builder.Property(r => r.Tipo).ComoTexto();
        builder.Property(r => r.Frequencia).ComoTexto();
        builder.Property(r => r.FimDeSemana).ComoTexto();
        builder.Property(r => r.Modelo).ComoJson().HasColumnType("mediumtext");
    }
}

public sealed class MapeamentoLancamento : IEntityTypeConfiguration<Lancamento>
{
    public void Configure(EntityTypeBuilder<Lancamento> builder)
    {
        builder.Ignore(l => l.PossuiConciliacao);
        builder.Ignore(l => l.ItensAtivos);
        builder.Property(l => l.Data);
        builder.Property(l => l.Descricao).HasMaxLength(ModeloLancamento.TamanhoDescricao);
        builder.Property(l => l.Observacao).HasMaxLength(ModeloLancamento.TamanhoObservacao);
        builder.Property(l => l.FormaPagamento).HasConversion(
            v => v == null ? null : ConvencaoNomes.EmSnakeCase(v.Value.ToString()),
            v => v == null ? null : Conversores.LerEnum<FormaPagamento>(v)).HasMaxLength(30);
        builder.Referenciar<Lancamento, Conta>(l => new { l.TenantId, l.ContaId });
        builder.Referenciar<Lancamento, Contato>(l => new { l.TenantId, l.ContatoId });
        builder.Referenciar<Lancamento, Lancamento>(l => new { l.TenantId, l.EstornoDeId });
        builder.HasOne(l => l.Fatura)
            .WithMany()
            .HasForeignKey(l => new { l.TenantId, l.FaturaId })
            .HasPrincipalKey(f => new { f.TenantId, f.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Recorrencia)
            .WithMany()
            .HasForeignKey(l => new { l.TenantId, l.RecorrenciaId })
            .HasPrincipalKey(r => new { r.TenantId, r.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(l => l.Itens)
            .WithOne()
            .HasForeignKey(i => new { i.TenantId, i.LancamentoId })
            .HasPrincipalKey(l => new { l.TenantId, l.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(l => l.Tags)
            .WithOne()
            .HasForeignKey(t => new { t.TenantId, t.LancamentoId })
            .HasPrincipalKey(l => new { l.TenantId, l.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(l => new { l.TenantId, l.RecorrenciaId, l.Seq }).IsUnique();
        builder.HasIndex(l => new { l.TenantId, l.Data, l.Ordem, l.Id });
        builder.HasIndex(l => new { l.TenantId, l.ContaId, l.Data });
        builder.HasIndex(l => new { l.TenantId, l.DataCompetencia });
    }
}

public sealed class MapeamentoLancamentoItem : IEntityTypeConfiguration<LancamentoItem>
{
    public void Configure(EntityTypeBuilder<LancamentoItem> builder)
    {
        builder.Property(i => i.Tipo).ComoTexto();
        builder.Referenciar<LancamentoItem, Categoria>(i => new { i.TenantId, i.CategoriaId });
        builder.Referenciar<LancamentoItem, Centro>(i => new { i.TenantId, i.CentroId });
        builder.Referenciar<LancamentoItem, Projeto>(i => new { i.TenantId, i.ProjetoId });
        builder.Referenciar<LancamentoItem, Conta>(i => new { i.TenantId, i.ContaDestinoId });
    }
}

public sealed class MapeamentoLancamentoTag : IEntityTypeConfiguration<LancamentoTag>
{
    public void Configure(EntityTypeBuilder<LancamentoTag> builder)
    {
        builder.Referenciar<LancamentoTag, Tag>(t => new { t.TenantId, t.TagId });
        builder.HasIndex(t => new { t.TenantId, t.LancamentoId, t.TagId }).IsUnique();
    }
}
