using Dominio.Acesso;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dados.Mapeamentos;

public static class Tamanhos
{
    public const int Email = 254;
    public const int Nome = 120;
    public const int Hash = 32;
    public const int Ip = 45;
    public const int Agente = 300;
}

public sealed class MapeamentoUsuario : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Email).HasMaxLength(Tamanhos.Email).UseCollation("utf8mb4_bin");
        builder.Property(u => u.Nome).HasMaxLength(Tamanhos.Nome);
        builder.Property(u => u.SenhaHash).HasMaxLength(200);
        builder.Property(u => u.MfaSegredo).HasMaxLength(500);
        builder.HasIndex(u => u.Email).IsUnique();
    }
}

public sealed class MapeamentoTenant : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Nome).HasMaxLength(Tamanhos.Nome);
        builder.Property(t => t.Tipo).ComoTexto();
        builder.Property(t => t.Fuso).HasMaxLength(60);
        builder.Property(t => t.ChaveIa).HasMaxLength(600);
    }
}

public sealed class MapeamentoMembro : IEntityTypeConfiguration<Membro>
{
    private const string UsuarioAtivo = "UsuarioAtivoId";

    public void Configure(EntityTypeBuilder<Membro> builder)
    {
        builder.Property(m => m.Papel).ComoTexto();
        builder.Property(m => m.Permissoes).ComoJson().HasMaxLength(500);
        builder.Property(m => m.Contas).ComoJson().HasColumnType("mediumtext");
        builder.HasOne<Usuario>().WithMany().HasForeignKey(m => m.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.Property<Guid?>(UsuarioAtivo).HasComputedColumnSql("IF(excluido_em IS NULL, usuario_id, NULL)", false);
        builder.HasIndex(nameof(Membro.TenantId), UsuarioAtivo).IsUnique();
    }
}

public sealed class MapeamentoConvite : IEntityTypeConfiguration<Convite>
{
    public void Configure(EntityTypeBuilder<Convite> builder)
    {
        builder.Property(c => c.Email).HasMaxLength(Tamanhos.Email).UseCollation("utf8mb4_bin");
        builder.Property(c => c.Papel).ComoTexto();
        builder.Property(c => c.Permissoes).ComoJson().HasMaxLength(500);
        builder.Property(c => c.Contas).ComoJson().HasColumnType("mediumtext");
        builder.Property(c => c.TokenHash).HasMaxLength(Tamanhos.Hash);
        builder.HasIndex(c => c.TokenHash).IsUnique();
    }
}

public sealed class MapeamentoSessao : IEntityTypeConfiguration<Sessao>
{
    public void Configure(EntityTypeBuilder<Sessao> builder)
    {
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Tipo).ComoTexto();
        builder.Property(s => s.Ip).HasMaxLength(Tamanhos.Ip);
        builder.Property(s => s.Agente).HasMaxLength(Tamanhos.Agente);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(s => s.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(s => s.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MapeamentoTokenUsuario : IEntityTypeConfiguration<TokenUsuario>
{
    public void Configure(EntityTypeBuilder<TokenUsuario> builder)
    {
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Finalidade).ComoTexto();
        builder.Property(t => t.TokenHash).HasMaxLength(Tamanhos.Hash);
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasOne<Usuario>().WithMany().HasForeignKey(t => t.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MapeamentoRefreshToken : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.TokenHash).HasMaxLength(Tamanhos.Hash);
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasOne<Sessao>().WithMany().HasForeignKey(t => t.SessaoId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MapeamentoCodigoRecuperacao : IEntityTypeConfiguration<CodigoRecuperacao>
{
    public void Configure(EntityTypeBuilder<CodigoRecuperacao> builder)
    {
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.CodigoHash).HasMaxLength(Tamanhos.Hash);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(c => c.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
