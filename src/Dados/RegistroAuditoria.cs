using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dados.Mapeamentos;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Dados;

public static class RegistroAuditoria
{
    private static readonly HashSet<string> Ignoradas =
    [
        nameof(EntidadeTenant.TenantId),
        nameof(EntidadeTenant.Rev),
        nameof(EntidadeTenant.CriadoEm),
        nameof(EntidadeTenant.CriadoPor),
        nameof(EntidadeTenant.AtualizadoEm),
        nameof(EntidadeTenant.ExcluidoEm),
    ];

    private static readonly JsonSerializerOptions Json = new()
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static Auditoria? Criar(EntityEntry<EntidadeTenant> entrada, ContextoAtual atual, DateTime agora)
    {
        if (entrada.Metadata.ClrType.GetCustomAttribute<NaoAuditarAttribute>() is not null)
        {
            return null;
        }

        var acao = AcaoDe(entrada);
        var propriedades = entrada.Properties
            .Where(p => DeveAuditar(p) && (acao != AcaoAuditoria.Editar || p.IsModified))
            .ToList();
        if (acao == AcaoAuditoria.Editar && propriedades.Count == 0)
        {
            return null;
        }

        return new Auditoria
        {
            Id = Guid.CreateVersion7(),
            TenantId = atual.TenantId,
            UsuarioId = atual.UsuarioId,
            Ip = atual.Ip,
            Entidade = ConvencaoNomes.EmSnakeCase(entrada.Metadata.ClrType.Name),
            EntidadeId = entrada.Entity.Id,
            Acao = acao,
            Antes = acao == AcaoAuditoria.Criar ? null : Serializar(propriedades, p => p.OriginalValue),
            Depois = acao == AcaoAuditoria.Excluir ? null : Serializar(propriedades, p => p.CurrentValue),
            CriadoEm = agora,
        };
    }

    private static AcaoAuditoria AcaoDe(EntityEntry<EntidadeTenant> entrada) => entrada switch
    {
        { State: EntityState.Added } => AcaoAuditoria.Criar,
        { Entity.ExcluidoEm: not null } => AcaoAuditoria.Excluir,
        _ => AcaoAuditoria.Editar,
    };

    private static bool DeveAuditar(PropertyEntry propriedade) =>
        propriedade.Metadata.PropertyInfo is { } info
        && !Ignoradas.Contains(info.Name)
        && info.GetCustomAttribute<NaoAuditarAttribute>() is null;

    private static string Serializar(IEnumerable<PropertyEntry> propriedades, Func<PropertyEntry, object?> valor) =>
        JsonSerializer.Serialize(
            propriedades.ToDictionary(p => JsonNamingPolicy.CamelCase.ConvertName(p.Metadata.Name), valor),
            Json);
}
