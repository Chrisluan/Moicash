using System.ComponentModel.DataAnnotations;
using Dominio.Acesso;

namespace Api.Features.Autenticacao;

public sealed record DadosCadastro(
    [property: Required, StringLength(120)] string Nome,
    [property: Required, EmailAddress, StringLength(254)] string Email,
    [property: Required, StringLength(128)] string Senha,
    [property: Required, StringLength(120)] string NomeEspaco,
    TipoTenant TipoEspaco);

public sealed record DadosEntrada(
    [property: Required, StringLength(254)] string Email,
    [property: Required, StringLength(128)] string Senha,
    [property: StringLength(30)] string? CodigoMfa = null);

public sealed record DadosRenovacao([property: Required, StringLength(100)] string RefreshToken);

public sealed record DadosRecuperacao([property: Required, EmailAddress, StringLength(254)] string Email);

public sealed record DadosRedefinicao(
    [property: Required, StringLength(100)] string Token,
    [property: Required, StringLength(128)] string NovaSenha);

public sealed record DadosConfirmacao([property: Required, StringLength(100)] string Token);

public sealed record OpcoesAutenticacao(bool EmailAtivo);
