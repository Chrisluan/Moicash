namespace Api.Infra.Planilhas;

public readonly record struct Dinheiro(long Centavos);

public sealed record Tabela(string Nome, IReadOnlyList<string> Colunas, IReadOnlyList<object?[]> Linhas);

public enum FormatoPlanilha
{
    Csv,
    Xlsx,
}

public static class Planilha
{
    public static IResult ComoArquivo(this Tabela tabela, FormatoPlanilha formato) => formato == FormatoPlanilha.Csv
        ? Results.File(EscritorCsv.Escrever(tabela), "text/csv; charset=utf-8", $"{tabela.Nome}.csv")
        : Results.File(
            EscritorXlsx.Escrever(tabela),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"{tabela.Nome}.xlsx");
}
