namespace Api.Infra.Planilhas;

public readonly record struct Celula(string Texto, decimal? Numero = null)
{
    public bool Vazia => string.IsNullOrWhiteSpace(Texto);
}
