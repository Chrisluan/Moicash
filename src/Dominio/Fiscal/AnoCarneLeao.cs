using Dominio.Comum;

namespace Dominio.Fiscal;

public sealed class AnoCarneLeao : EntidadeTenant
{
    public const int MaximoDependentes = 20;

    public int Ano { get; set; }

    public int Dependentes { get; set; }

    public void Definir(int dependentes) => Dependentes = dependentes is >= 0 and <= MaximoDependentes
        ? dependentes
        : throw ErroAplicacao.Invalido("dependentes_invalidos", $"Informe de 0 a {MaximoDependentes} dependentes");
}
