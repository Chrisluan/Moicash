using System.Globalization;
using MySqlConnector;

namespace Api.Infra;

public static class ConfiguracaoAmbiente
{
    private const uint SegundosParaConectar = 5;

    public static string LerConexaoBanco(IConfiguration configuracao) =>
        new MySqlConnectionStringBuilder
        {
            Server = Exigir(configuracao, "DB_HOST"),
            Port = LerPorta(Exigir(configuracao, "DB_PORT")),
            Database = Exigir(configuracao, "DB_NAME"),
            UserID = Exigir(configuracao, "DB_USER"),
            Password = configuracao["DB_PASS"] ?? string.Empty,
            ConnectionTimeout = SegundosParaConectar,
        }.ConnectionString;

    public static string LerPastaDados(IConfiguration configuracao) =>
        Path.GetFullPath(Exigir(configuracao, "DATA_DIR"));

    private static string Exigir(IConfiguration configuracao, string nome) =>
        configuracao[nome] is { Length: > 0 } valor
            ? valor
            : throw new InvalidOperationException($"Variável de ambiente obrigatória ausente: {nome}");

    private static uint LerPorta(string valor) =>
        ushort.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var porta)
            ? porta
            : throw new InvalidOperationException("DB_PORT inválida");
}
