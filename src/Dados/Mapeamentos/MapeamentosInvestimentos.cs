using Dominio.Cadastros;
using Dominio.Investimentos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dados.Mapeamentos;

public sealed class MapeamentoAtivo : IEntityTypeConfiguration<Ativo>
{
    public void Configure(EntityTypeBuilder<Ativo> builder)
    {
        builder.Property(a => a.Nome).HasMaxLength(Cadastro.TamanhoNomePadrao);
        builder.Property(a => a.Codigo).HasMaxLength(Ativo.TamanhoCodigo);
        builder.Property(a => a.Classe).ComoTexto();
        builder.Property(a => a.Moeda).HasMaxLength(3);
    }
}

public sealed class MapeamentoOperacao : IEntityTypeConfiguration<Operacao>
{
    public void Configure(EntityTypeBuilder<Operacao> builder)
    {
        builder.Property(o => o.Tipo).ComoTexto();
        builder.Property(o => o.Quantidade).HasPrecision(28, 10);
        builder.Property(o => o.Cambio).HasPrecision(28, 10);
        builder.Property(o => o.Instituicao).HasMaxLength(Operacao.TamanhoInstituicao);
        builder.HasIndex(o => new { o.TenantId, o.Data, o.Id });
        builder.Referenciar<Operacao, Ativo>(o => new { o.TenantId, o.AtivoId });
    }
}

public sealed class MapeamentoCotacao : IEntityTypeConfiguration<Cotacao>
{
    public void Configure(EntityTypeBuilder<Cotacao> builder)
    {
        builder.Property(c => c.Valor).HasPrecision(28, 10);
        builder.HasIndex(c => new { c.TenantId, c.AtivoId, c.Data }).IsUnique();
        builder.Referenciar<Cotacao, Ativo>(c => new { c.TenantId, c.AtivoId });
    }
}

public sealed class MapeamentoAlvoAlocacao : IEntityTypeConfiguration<AlvoAlocacao>
{
    public void Configure(EntityTypeBuilder<AlvoAlocacao> builder)
    {
        builder.Property(a => a.Classe).ComoTexto();
        builder.HasIndex(a => new { a.TenantId, a.Classe }).IsUnique();
    }
}

public sealed class MapeamentoIndiceMensal : IEntityTypeConfiguration<IndiceMensal>
{
    public void Configure(EntityTypeBuilder<IndiceMensal> builder)
    {
        builder.HasKey(i => new { i.Codigo, i.Mes });
        builder.Property(i => i.Codigo).HasMaxLength(IndiceMensal.TamanhoCodigo);
        builder.Property(i => i.Percentual).HasPrecision(28, 10);
    }
}
