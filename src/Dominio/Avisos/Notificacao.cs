using Dominio.Comum;

namespace Dominio.Avisos;

public enum TipoNotificacao
{
    Vencimentos,
}

[NaoAuditar]
public sealed class Notificacao : EntidadeTenant
{
    public const int TamanhoTitulo = 200;
    public const int TamanhoTexto = 2000;

    public Guid MembroId { get; set; }

    public TipoNotificacao Tipo { get; set; }

    public DateOnly Data { get; set; }

    public string Titulo { get; set; } = string.Empty;

    public string Texto { get; set; } = string.Empty;

    public DateTime? LidaEm { get; set; }
}
