using Dominio.Comum;
using Dominio.Sincronizacao;
using Dominio.Trabalhos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dados.Mapeamentos;

public sealed class MapeamentoAuditoria : IEntityTypeConfiguration<Auditoria>
{
    public void Configure(EntityTypeBuilder<Auditoria> builder)
    {
        builder.Property(a => a.Ip).HasMaxLength(Tamanhos.Ip);
        builder.Property(a => a.Entidade).HasMaxLength(60);
        builder.Property(a => a.Acao).ComoTexto();
        builder.Property(a => a.Antes).HasColumnType("json");
        builder.Property(a => a.Depois).HasColumnType("json");
    }
}

public sealed class MapeamentoSyncOperacao : IEntityTypeConfiguration<SyncOperacao>
{
    public void Configure(EntityTypeBuilder<SyncOperacao> builder) =>
        builder.Property(o => o.Resultado).HasColumnType("mediumtext");
}

public sealed class MapeamentoTravaTrabalho : IEntityTypeConfiguration<TravaTrabalho>
{
    public void Configure(EntityTypeBuilder<TravaTrabalho> builder)
    {
        builder.HasKey(t => t.Nome);
        builder.Property(t => t.Nome).HasMaxLength(60);
    }
}
