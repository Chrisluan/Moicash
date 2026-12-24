using Dominio.Cadastros;
using Dominio.FiltrosSalvos;
using Dominio.Regras;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dados.Mapeamentos;

public sealed class MapeamentoRegraClassificacao : IEntityTypeConfiguration<RegraClassificacao>
{
    public void Configure(EntityTypeBuilder<RegraClassificacao> builder)
    {
        builder.Property(r => r.Nome).HasMaxLength(Cadastro.TamanhoNomePadrao);
        builder.Referenciar<RegraClassificacao, Categoria>(r => new { r.TenantId, r.CategoriaId });
        builder.Referenciar<RegraClassificacao, Centro>(r => new { r.TenantId, r.CentroId });
        builder.Referenciar<RegraClassificacao, Projeto>(r => new { r.TenantId, r.ProjetoId });
        builder.Referenciar<RegraClassificacao, Contato>(r => new { r.TenantId, r.ContatoId });
    }
}

public sealed class MapeamentoFiltroSalvo : IEntityTypeConfiguration<FiltroSalvo>
{
    public void Configure(EntityTypeBuilder<FiltroSalvo> builder)
    {
        builder.Property(f => f.Nome).HasMaxLength(Cadastro.TamanhoNomePadrao);
        builder.Property(f => f.Consulta).HasMaxLength(FiltroSalvo.TamanhoConsulta);
    }
}
