namespace Dominio.Comum;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Class)]
public sealed class NaoAuditarAttribute : Attribute;
