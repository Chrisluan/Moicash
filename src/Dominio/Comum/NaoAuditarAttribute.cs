namespace Dominio.Comum;

[AttributeUsage(AttributeTargets.Property)]
public sealed class NaoAuditarAttribute : Attribute;
