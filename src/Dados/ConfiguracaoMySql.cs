using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace Dados;

public static class ConfiguracaoMySql
{
    private static readonly MySqlServerVersion VersaoMinima = new(new Version(8, 0, 0));

    public static DbContextOptionsBuilder UsarMySqlFinancas(this DbContextOptionsBuilder opcoes, string conexao) =>
        opcoes.UseMySql(
            new MySqlConnectionStringBuilder(conexao)
            {
                GuidFormat = MySqlGuidFormat.Binary16,
                DateTimeKind = MySqlDateTimeKind.Utc,
            }.ConnectionString,
            VersaoMinima);
}
