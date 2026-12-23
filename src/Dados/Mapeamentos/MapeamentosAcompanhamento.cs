using Dominio.Acesso;
using Dominio.Anexos;
using Dominio.Avisos;
using Dominio.Cadastros;
using Dominio.Importacoes;
using Dominio.Lancamentos;
using Dominio.Metas;
using Dominio.Transferencias;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dados.Mapeamentos;

public sealed class MapeamentoMeta : IEntityTypeConfiguration<Meta>
{
    public void Configure(EntityTypeBuilder<Meta> builder)
    {
        builder.Ignore(m => m.AlvoId);
        builder.Property(m => m.Nome).HasMaxLength(Cadastro.TamanhoNomePadrao);
        builder.Property(m => m.Tipo).ComoTexto();
        builder.Property(m => m.Moeda).HasMaxLength(3);
        builder.Referenciar<Meta, Categoria>(m => new { m.TenantId, m.CategoriaId });
        builder.Referenciar<Meta, Centro>(m => new { m.TenantId, m.CentroId });
        builder.Referenciar<Meta, Projeto>(m => new { m.TenantId, m.ProjetoId });
    }
}

public sealed class MapeamentoAnexo : IEntityTypeConfiguration<Anexo>
{
    public void Configure(EntityTypeBuilder<Anexo> builder)
    {
        builder.Property(a => a.Nome).HasMaxLength(Anexo.TamanhoNome);
        builder.Property(a => a.TipoConteudo).HasMaxLength(60);
        builder.HasOne<Lancamento>()
            .WithMany(l => l.Anexos)
            .HasForeignKey(a => new { a.TenantId, a.LancamentoId })
            .HasPrincipalKey(l => new { l.TenantId, l.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MapeamentoImportacao : IEntityTypeConfiguration<Importacao>
{
    public void Configure(EntityTypeBuilder<Importacao> builder)
    {
        builder.Property(i => i.Chave).HasMaxLength(Importacao.TamanhoChave);
        builder.Referenciar<Importacao, Conta>(i => new { i.TenantId, i.ContaId });
        builder.Referenciar<Importacao, Lancamento>(i => new { i.TenantId, i.LancamentoId });
        builder.HasIndex(i => new { i.TenantId, i.ContaId, i.Chave }).IsUnique();
    }
}

public sealed class MapeamentoTransferenciaProgramada : IEntityTypeConfiguration<TransferenciaProgramada>
{
    public void Configure(EntityTypeBuilder<TransferenciaProgramada> builder)
    {
        builder.Property(t => t.Nome).HasMaxLength(Cadastro.TamanhoNomePadrao);
        builder.Property(t => t.Tipo).ComoTexto();
        builder.Referenciar<TransferenciaProgramada, Conta>(t => new { t.TenantId, t.ContaOrigemId });
        builder.Referenciar<TransferenciaProgramada, Conta>(t => new { t.TenantId, t.ContaDestinoId });
    }
}

public sealed class MapeamentoTransferenciaGerada : IEntityTypeConfiguration<TransferenciaGerada>
{
    public void Configure(EntityTypeBuilder<TransferenciaGerada> builder)
    {
        builder.Referenciar<TransferenciaGerada, TransferenciaProgramada>(t => new { t.TenantId, t.RegraId });
        builder.Referenciar<TransferenciaGerada, Lancamento>(t => new { t.TenantId, t.EntradaId });
        builder.Referenciar<TransferenciaGerada, Lancamento>(t => new { t.TenantId, t.LancamentoId });
        builder.HasIndex(t => new { t.TenantId, t.EntradaId, t.RegraId }).IsUnique();
    }
}

public sealed class MapeamentoNotificacao : IEntityTypeConfiguration<Notificacao>
{
    public void Configure(EntityTypeBuilder<Notificacao> builder)
    {
        builder.Property(n => n.Tipo).ComoTexto();
        builder.Property(n => n.Titulo).HasMaxLength(Notificacao.TamanhoTitulo);
        builder.Property(n => n.Texto).HasMaxLength(Notificacao.TamanhoTexto);
        builder.Referenciar<Notificacao, Membro>(n => new { n.TenantId, n.MembroId });
        builder.HasIndex(n => new { n.TenantId, n.MembroId, n.Tipo, n.Data }).IsUnique();
    }
}

public sealed class MapeamentoPreferencia : IEntityTypeConfiguration<Preferencia>
{
    public void Configure(EntityTypeBuilder<Preferencia> builder)
    {
        builder.Property(p => p.Painel).ComoJson().HasMaxLength(500);
        builder.Referenciar<Preferencia, Membro>(p => new { p.TenantId, p.MembroId });
        builder.HasIndex(p => new { p.TenantId, p.MembroId }).IsUnique();
    }
}
