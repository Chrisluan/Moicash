using Dominio.Comum;

namespace Dominio.Cadastros;

public sealed class Projeto : Cadastro
{
    public DateOnly? Inicio { get; set; }

    public DateOnly? Fim { get; set; }

    public static void ValidarPeriodo(DateOnly? inicio, DateOnly? fim)
    {
        if (fim < inicio)
        {
            throw ErroAplicacao.Invalido("periodo_invalido", "O fim deve ser depois do início");
        }
    }
}
