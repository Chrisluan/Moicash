using Dominio.Cadastros;
using Dominio.Lancamentos;
using Dominio.Negocios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dados.Mapeamentos;

public sealed class MapeamentoCenario : IEntityTypeConfiguration<Cenario>
{
    public void Configure(EntityTypeBuilder<Cenario> builder) => builder.Property(c => c.Nome).HasMaxLength(Cadastro.TamanhoNomePadrao);
}

public sealed class MapeamentoProposta : IEntityTypeConfiguration<Proposta>
{
    public void Configure(EntityTypeBuilder<Proposta> builder)
    {
        builder.Property(p => p.Titulo).HasMaxLength(Proposta.TamanhoTitulo);
        builder.Property(p => p.Observacao).HasMaxLength(Proposta.TamanhoObservacao);
        builder.Property(p => p.Situacao).ComoTexto();
        builder.Property(p => p.Itens).ComoJson().HasColumnType("mediumtext");
        builder.HasIndex(p => new { p.TenantId, p.Numero }).IsUnique();
        builder.Referenciar<Proposta, Contato>(p => new { p.TenantId, p.ContatoId });
        builder.Referenciar<Proposta, Lancamento>(p => new { p.TenantId, p.LancamentoId });
    }
}
