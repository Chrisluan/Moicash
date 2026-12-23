namespace Dominio.Comum;

public enum TipoErro
{
    Invalido,
    NaoAutenticado,
    Proibido,
    NaoEncontrado,
    Conflito,
    RevDivergente,
    RevAusente,
    MuitasTentativas,
    Indisponivel,
}

public sealed class ErroAplicacao(TipoErro tipo, string codigo, string mensagem) : Exception(mensagem)
{
    public TipoErro Tipo { get; } = tipo;

    public string Codigo { get; } = codigo;

    public static ErroAplicacao NaoEncontrado() =>
        new(TipoErro.NaoEncontrado, "nao_encontrado", "Registro não encontrado");

    public static ErroAplicacao RevDivergente() =>
        new(TipoErro.RevDivergente, "rev_divergente", "O registro foi alterado por outra pessoa");

    public static ErroAplicacao SemPermissao() =>
        new(TipoErro.Proibido, "sem_permissao", "Você não tem permissão para esta ação");

    public static ErroAplicacao Invalido(string codigo, string mensagem) => new(TipoErro.Invalido, codigo, mensagem);

    public static ErroAplicacao Conflito(string codigo, string mensagem) => new(TipoErro.Conflito, codigo, mensagem);
}
