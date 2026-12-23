using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Dados;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Api.Features.Copias;

public sealed record Ligacao(Type Alvo, PropertyInfo Propriedade)
{
    public Guid? Ler(object registro) => (Guid?)Propriedade.GetValue(registro);

    public void Trocar(object registro, Guid? valor) => Propriedade.SetValue(registro, valor);

    public bool Opcional => Propriedade.PropertyType == typeof(Guid?);
}

public sealed class EsquemaCopia
{
    private static readonly HashSet<string> Internas =
    [
        nameof(EntidadeTenant.TenantId),
        nameof(EntidadeTenant.Rev),
        nameof(EntidadeTenant.CriadoEm),
        nameof(EntidadeTenant.AtualizadoEm),
        nameof(EntidadeTenant.ExcluidoEm),
        nameof(EntidadeTenant.CriadoPor),
    ];

    private readonly IModel modelo;

    public EsquemaCopia(FinancasContexto contexto)
    {
        modelo = contexto.Model;
        Json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            NumberHandling = JsonNumberHandling.Strict,
            RespectNullableAnnotations = true,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false) },
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { ManterColunas } },
        };
    }

    public JsonSerializerOptions Json { get; }

    public List<Ligacao> Ligacoes(Type tipo) => modelo.FindEntityType(tipo)!.GetForeignKeys()
        .Where(chave => chave.PrincipalEntityType.ClrType.IsAssignableTo(typeof(IDoTenant)))
        .Select(chave => new Ligacao(
            chave.PrincipalEntityType.ClrType,
            chave.Properties.Single(p => p.Name != nameof(IDoTenant.TenantId)).PropertyInfo!))
        .ToList();

    public void ExigirTamanhos(object registro)
    {
        foreach (var propriedade in modelo.FindEntityType(registro.GetType())!.GetProperties())
        {
            if (propriedade.PropertyInfo?.GetValue(registro) is string texto && texto.Length > propriedade.GetMaxLength())
            {
                throw ErroAplicacao.Invalido("copia_invalida", "O arquivo tem um texto maior do que o permitido");
            }
        }
    }

    private void ManterColunas(JsonTypeInfo tipo)
    {
        if (modelo.FindEntityType(tipo.Type) is not { } entidade)
        {
            return;
        }

        foreach (var propriedade in tipo.Properties.ToList())
        {
            var membro = propriedade.AttributeProvider as PropertyInfo;
            if (membro?.SetMethod is not { IsPublic: true } || entidade.FindProperty(membro.Name) is null || Internas.Contains(membro.Name))
            {
                tipo.Properties.Remove(propriedade);
            }
        }
    }
}
