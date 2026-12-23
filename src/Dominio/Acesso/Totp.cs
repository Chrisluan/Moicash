using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Dominio.Acesso;

public static class Totp
{
    private const int SegundosPorPasso = 30;
    private const int Tolerancia = 1;
    private const int BytesSegredo = 20;

    public static byte[] GerarSegredo() => RandomNumberGenerator.GetBytes(BytesSegredo);

    public static long PassoEm(DateTimeOffset instante) => instante.ToUnixTimeSeconds() / SegundosPorPasso;

    public static long? Validar(byte[] segredo, string codigo, DateTimeOffset agora)
    {
        var atual = PassoEm(agora);
        for (var passo = atual - Tolerancia; passo <= atual + Tolerancia; passo++)
        {
            if (CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(Calcular(segredo, passo)),
                Encoding.UTF8.GetBytes(codigo.Trim())))
            {
                return passo;
            }
        }

        return null;
    }

    public static string Calcular(byte[] segredo, long passo)
    {
        Span<byte> contador = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(contador, passo);
        var hash = HMACSHA1.HashData(segredo, contador);
        var inicio = hash[^1] & 0x0F;
        var numero = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(inicio, 4)) & int.MaxValue;
        return (numero % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }
}
