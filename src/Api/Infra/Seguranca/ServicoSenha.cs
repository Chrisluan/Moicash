using Dominio.Comum;
using Microsoft.AspNetCore.Identity;

namespace Api.Infra.Seguranca;

public sealed class ServicoSenha(IPasswordHasher<ServicoSenha> hasher)
{
    private const int Minimo = 10;
    private const int Maximo = 128;

    private readonly Lazy<string> hashFicticio = new(() => hasher.HashPassword(null!, Guid.NewGuid().ToString()));

    public string Gerar(string senha) =>
        senha.Length is >= Minimo and <= Maximo
            ? hasher.HashPassword(this, senha)
            : throw ErroAplicacao.Invalido("senha_invalida", $"Use uma senha de {Minimo} a {Maximo} caracteres");

    public bool Conferir(string? hash, string senha) =>
        senha.Length <= Maximo
        && hasher.VerifyHashedPassword(this, hash ?? hashFicticio.Value, senha) != PasswordVerificationResult.Failed
        && hash is not null;
}
