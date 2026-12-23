using Dominio.Comum;

namespace Dominio.Cadastros;

public static class Documento
{
    public const int TamanhoCnpj = 14;

    private const int TamanhoCpf = 11;
    private const int Verificadores = 2;
    private const int PesoMaximoCpf = 11;
    private const int PesoMaximoCnpj = 9;

    public static string? Normalizar(string? documento)
    {
        if (string.IsNullOrWhiteSpace(documento))
        {
            return null;
        }

        var limpo = string.Concat(documento.Where(c => c is not ('.' or '-' or '/' or ' '))).ToUpperInvariant();
        return limpo.Length switch
        {
            TamanhoCpf when Confere(limpo, char.IsAsciiDigit, PesoMaximoCpf) => limpo,
            TamanhoCnpj when Confere(limpo, char.IsAsciiLetterOrDigit, PesoMaximoCnpj) => limpo,
            _ => throw ErroAplicacao.Invalido("documento_invalido", "CPF ou CNPJ inválido"),
        };
    }

    private static bool Confere(string documento, Func<char, bool> permitido, int pesoMaximo)
    {
        var raiz = documento[..^Verificadores];
        if (!raiz.All(permitido) || !documento[^Verificadores..].All(char.IsAsciiDigit) || raiz.Distinct().Count() == 1)
        {
            return false;
        }

        var primeiro = raiz + Digito(raiz, pesoMaximo);
        return documento == primeiro + Digito(primeiro, pesoMaximo);
    }

    private static char Digito(string texto, int pesoMaximo)
    {
        var soma = 0;
        var peso = 2;
        foreach (var caractere in texto.Reverse())
        {
            soma += (caractere - '0') * peso;
            peso = peso == pesoMaximo ? 2 : peso + 1;
        }

        var resto = soma % 11;
        return (char)('0' + (resto < 2 ? 0 : 11 - resto));
    }
}
