using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dados.Mapeamentos;

public static class Conversores
{
    private const int TamanhoEnum = 30;

    private static readonly JsonSerializerOptions Json = new()
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static PropertyBuilder<T> ComoTexto<T>(this PropertyBuilder<T> propriedade)
        where T : struct, Enum =>
        propriedade
            .HasConversion(v => ConvencaoNomes.EmSnakeCase(v.ToString()), v => LerEnum<T>(v))
            .HasMaxLength(TamanhoEnum);

    public static PropertyBuilder<T?> ComoTexto<T>(this PropertyBuilder<T?> propriedade)
        where T : struct, Enum =>
        propriedade
            .HasConversion(v => ConvencaoNomes.EmSnakeCase(v!.Value.ToString()), v => LerEnum<T>(v))
            .HasMaxLength(TamanhoEnum);

    public static PropertyBuilder<T> ComoJson<T>(this PropertyBuilder<T> propriedade) =>
        propriedade.HasConversion(
            v => JsonSerializer.Serialize(v, Json),
            v => JsonSerializer.Deserialize<T>(v, Json)!,
            new ValueComparer<T>(
                (a, b) => JsonSerializer.Serialize(a, Json) == JsonSerializer.Serialize(b, Json),
                v => JsonSerializer.Serialize(v, Json).GetHashCode(StringComparison.Ordinal),
                v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, Json), Json)!));

    public static T LerEnum<T>(string valor)
        where T : struct, Enum =>
        Enum.Parse<T>(valor.Replace("_", string.Empty, StringComparison.Ordinal), true);
}
