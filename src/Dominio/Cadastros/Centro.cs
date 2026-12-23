namespace Dominio.Cadastros;

public enum TipoCentro
{
    Custo,
    Lucro,
}

public sealed class Centro : Cadastro
{
    public TipoCentro Tipo { get; set; }
}
