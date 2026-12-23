using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Dominio.Acesso;

public static class Segredos
{
    private const int BytesToken = 32;
    private const int BytesCodigo = 10;

    public static string GerarToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(BytesToken));

    public static string GerarCodigoRecuperacao() =>
        string.Join('-', Base32.Codificar(RandomNumberGenerator.GetBytes(BytesCodigo)).Chunk(4).Select(p => new string(p)));

    public static byte[] Hash(string valor) => SHA256.HashData(Encoding.UTF8.GetBytes(valor));

    public static byte[] HashCodigoRecuperacao(string codigo) =>
        Hash(codigo.Replace("-", string.Empty, StringComparison.Ordinal).Trim().ToUpperInvariant());
}
