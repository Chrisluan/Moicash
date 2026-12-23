using System.Text;

namespace Api.Infra.Planilhas;

public static class LeitorCsv
{
    private const string ProtegidosDeFormula = "=+-@\t\r";

    public static List<List<Celula>> Ler(string texto, char separador)
    {
        var linhas = new List<List<Celula>>();
        var linha = new List<Celula>();
        var campo = new StringBuilder();
        var entreAspas = false;
        for (var i = 0; i < texto.Length; i++)
        {
            var letra = texto[i];
            if (entreAspas)
            {
                if (letra != '"')
                {
                    campo.Append(letra);
                }
                else if (i + 1 < texto.Length && texto[i + 1] == '"')
                {
                    campo.Append('"');
                    i++;
                }
                else
                {
                    entreAspas = false;
                }
            }
            else if (letra == '"' && campo.Length == 0)
            {
                entreAspas = true;
            }
            else if (letra == separador)
            {
                FecharCampo();
            }
            else if (letra == '\n')
            {
                FecharLinha();
            }
            else if (letra != '\r')
            {
                campo.Append(letra);
            }
        }

        FecharLinha();
        return linhas;

        void FecharCampo()
        {
            linha.Add(new Celula(Desproteger(campo.ToString())));
            campo.Clear();
        }

        void FecharLinha()
        {
            FecharCampo();
            linhas.Add(linha);
            linha = [];
        }
    }

    private static string Desproteger(string texto) =>
        texto.Length > 1 && texto[0] == '\'' && ProtegidosDeFormula.Contains(texto[1], StringComparison.Ordinal) ? texto[1..] : texto;
}
