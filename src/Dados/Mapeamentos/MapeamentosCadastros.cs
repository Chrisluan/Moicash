using System.Linq.Expressions;
using Dominio.Cadastros;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dados.Mapeamentos;

public static class MapeamentoComum
{
    private const string NomeAtivo = "NomeAtivo";

    public static void TerNomeUnico<T>(this EntityTypeBuilder<T> construtor, int tamanho)
        where T : Cadastro
    {
        construtor.Property(c => c.Nome).HasMaxLength(tamanho);
        construtor.TerUnicoEntreAtivos(NomeAtivo, tamanho, "nome");
    }

    public static void TerUnicoEntreAtivos<T>(this EntityTypeBuilder<T> construtor, string coluna, int tamanho, string expressao)
        where T : EntidadeTenant
    {
        construtor.Property<string?>(coluna)
            .HasMaxLength(tamanho)
            .HasComputedColumnSql($"IF(excluido_em IS NULL, {expressao}, NULL)", false);
        construtor.HasIndex(nameof(IDoTenant.TenantId), coluna).IsUnique();
    }

    public static ReferenceCollectionBuilder<TAlvo, T> Referenciar<T, TAlvo>(
        this EntityTypeBuilder<T> construtor,
        Expression<Func<T, object?>> chave)
        where T : class, IDoTenant
        where TAlvo : class, IDoTenant =>
        construtor.HasOne<TAlvo>()
            .WithMany()
            .HasForeignKey(chave)
            .HasPrincipalKey(a => new { a.TenantId, a.Id })
            .OnDelete(DeleteBehavior.Restrict);
}

public sealed class MapeamentoTag : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder) => builder.TerNomeUnico(Tag.TamanhoNome);
}

public sealed class MapeamentoConta : IEntityTypeConfiguration<Conta>
{
    public void Configure(EntityTypeBuilder<Conta> builder)
    {
        builder.Property(c => c.CodigoContabil).HasMaxLength(Conta.TamanhoCodigoContabil);
        builder.TerNomeUnico(Cadastro.TamanhoNomePadrao);
        builder.Property(c => c.Tipo).ComoTexto();
        builder.Property(c => c.Moeda).HasMaxLength(3);
    }
}

public sealed class MapeamentoCategoria : IEntityTypeConfiguration<Categoria>
{
    public void Configure(EntityTypeBuilder<Categoria> builder)
    {
        builder.Property(c => c.Nome).HasMaxLength(Cadastro.TamanhoNomePadrao);
        builder.Property(c => c.Tipo).ComoTexto();
        builder.Property(c => c.CarneLeao).ComoTexto();
        builder.Property(c => c.GrupoDre).ComoTexto();
        builder.Property(c => c.Atividade).ComoTexto();
        builder.Property(c => c.CodigoContabil).HasMaxLength(Conta.TamanhoCodigoContabil);
        builder.TerUnicoEntreAtivos("ChaveAtiva", 200, "CONCAT(tipo, ':', IFNULL(HEX(pai_id), ''), ':', nome)");
        builder.Referenciar<Categoria, Categoria>(c => new { c.TenantId, c.PaiId });
    }
}

public sealed class MapeamentoCentro : IEntityTypeConfiguration<Centro>
{
    public void Configure(EntityTypeBuilder<Centro> builder)
    {
        builder.TerNomeUnico(Cadastro.TamanhoNomePadrao);
        builder.Property(c => c.Tipo).ComoTexto();
    }
}

public sealed class MapeamentoProjeto : IEntityTypeConfiguration<Projeto>
{
    public void Configure(EntityTypeBuilder<Projeto> builder) => builder.TerNomeUnico(Cadastro.TamanhoNomePadrao);
}

public sealed class MapeamentoContato : IEntityTypeConfiguration<Contato>
{
    public void Configure(EntityTypeBuilder<Contato> builder)
    {
        builder.Property(c => c.Endereco).HasMaxLength(Contato.TamanhoEndereco);
        builder.Property(c => c.Nome).HasMaxLength(Cadastro.TamanhoNomePadrao);
        builder.Property(c => c.Tipo).ComoTexto();
        builder.Property(c => c.Documento).HasMaxLength(Documento.TamanhoCnpj);
        builder.Property(c => c.Email).HasMaxLength(Contato.TamanhoEmail);
        builder.Property(c => c.Telefone).HasMaxLength(Contato.TamanhoTelefone);
        builder.TerUnicoEntreAtivos("DocumentoAtivo", Documento.TamanhoCnpj, "documento");
    }
}
