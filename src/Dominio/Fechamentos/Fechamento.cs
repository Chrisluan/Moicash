using Dominio.Comum;

namespace Dominio.Fechamentos;

public sealed class Fechamento : EntidadeTenant
{
    public DateOnly? Ate { get; set; }

    public void Definir(DateOnly? ate, DateOnly hoje)
    {
        if (ate > hoje)
        {
            throw ErroAplicacao.Invalido("data_futura", "O caixa só pode ser fechado até hoje");
        }

        Ate = ate;
    }
}
