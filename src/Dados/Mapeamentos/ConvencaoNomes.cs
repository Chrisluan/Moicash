using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace Dados.Mapeamentos;

public sealed partial class ConvencaoNomes : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        foreach (var entidade in modelBuilder.Metadata.GetEntityTypes())
        {
            entidade.SetTableName(EmSnakeCase(entidade.ClrType.Name));
            foreach (var propriedade in entidade.GetDeclaredProperties())
            {
                propriedade.SetColumnName(EmSnakeCase(propriedade.Name));
            }
        }
    }

    public static string EmSnakeCase(string nome) => InicioPalavra().Replace(nome, "_$1").ToLowerInvariant();

    [GeneratedRegex("(?<!^)([A-Z])")]
    private static partial Regex InicioPalavra();
}
