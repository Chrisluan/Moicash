using System.Text;

namespace Dominio.Acesso;

public static class Base32
{
    private const string Alfabeto = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string Codificar(ReadOnlySpan<byte> dados)
    {
        var texto = new StringBuilder();
        var acumulado = 0;
        var bits = 0;
        foreach (var valor in dados)
        {
            acumulado = ((acumulado << 8) | valor) & 0xFFFF;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                texto.Append(Alfabeto[(acumulado >> bits) & 31]);
            }
        }

        if (bits > 0)
        {
            texto.Append(Alfabeto[(acumulado << (5 - bits)) & 31]);
        }

        return texto.ToString();
    }
}
