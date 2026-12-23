using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Dominio.Comum;

namespace Dominio.Importacoes;

public sealed class Importacao : IDoTenant
{
    public const int TamanhoChave = 100;
    public const int MaximoLinhas = 2_000;
    public const int DiasDeTolerancia = 3;

    public Guid TenantId { get; set; }

    public Guid Id { get; set; }

    public Guid ContaId { get; set; }

    public required string Chave { get; set; }

    public Guid LancamentoId { get; set; }

    public DateTime CriadoEm { get; set; }

    public static string ChaveDoBanco(string fitid) => $"f:{Resumir(fitid)}";

    public static string ChaveDoConteudo(DateOnly data, long valorCentavos, string descricao, int ocorrencia) =>
        $"h:{Resumir(string.Create(CultureInfo.InvariantCulture, $"{data:yyyy-MM-dd}|{valorCentavos}|{descricao.Trim().ToUpperInvariant()}|{ocorrencia}"))}";

    private static string Resumir(string texto) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
}
