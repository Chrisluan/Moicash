using Dominio.Cadastros;
using Dominio.Comum;

namespace Dominio.FiltrosSalvos;

public sealed class FiltroSalvo : Cadastro
{
    public const int TamanhoConsulta = 500;

    public string Consulta { get; set; } = string.Empty;

    public void Definir(string? consulta)
    {
        var limpa = consulta?.Trim() ?? string.Empty;
        if (limpa.Length is 0 or > TamanhoConsulta)
        {
            throw ErroAplicacao.Invalido("filtro_invalido", "Escolha ao menos um filtro antes de salvar");
        }

        Consulta = limpa;
    }
}
