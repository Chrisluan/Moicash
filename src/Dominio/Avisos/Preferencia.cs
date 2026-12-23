using Dominio.Comum;

namespace Dominio.Avisos;

public enum QuadroPainel
{
    Saldos,
    Pendencias,
    Faturas,
    Metas,
    Evolucao,
    Categorias,
    Ganhos,
    Transferencias,
}

[NaoAuditar]
public sealed class Preferencia : EntidadeTenant
{
    public const int MaximoAntecedencia = 15;

    public Guid MembroId { get; set; }

    public List<QuadroPainel> Painel { get; set; } = [.. Enum.GetValues<QuadroPainel>()];

    public bool AvisarVencimentos { get; set; } = true;

    public bool AvisarPorEmail { get; set; }

    public int AntecedenciaDias { get; set; } = 1;

    public int Hora { get; set; } = 8;

    public void Definir(
        IReadOnlyList<QuadroPainel> painel,
        bool avisarVencimentos,
        bool avisarPorEmail,
        int antecedenciaDias,
        int hora)
    {
        if (antecedenciaDias is < 0 or > MaximoAntecedencia || hora is < 0 or > 23)
        {
            throw ErroAplicacao.Invalido("aviso_invalido", $"Use até {MaximoAntecedencia} dias de antecedência e uma hora de 0 a 23");
        }

        if (painel.Distinct().Count() != painel.Count || painel.Any(q => !Enum.IsDefined(q)))
        {
            throw ErroAplicacao.Invalido("painel_invalido", "Cada quadro aparece uma vez no painel");
        }

        Painel = [.. painel];
        AvisarVencimentos = avisarVencimentos;
        AvisarPorEmail = avisarPorEmail;
        AntecedenciaDias = antecedenciaDias;
        Hora = hora;
    }
}
