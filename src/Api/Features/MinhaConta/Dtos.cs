using System.ComponentModel.DataAnnotations;
using Api.Infra.Seguranca;
using Dominio.Acesso;

namespace Api.Features.MinhaConta;

public sealed record Perfil(
    Guid UsuarioId,
    string Nome,
    string Email,
    bool EmailConfirmado,
    bool MfaAtivo,
    bool Administrador,
    EspacoDoUsuario? EspacoAtual,
    IReadOnlyDictionary<string, NivelAcesso> Acessos,
    IReadOnlyList<EspacoDoUsuario> Espacos);

public sealed record SessaoAtiva(
    Guid Id,
    TipoSessao Tipo,
    string? Ip,
    string? Agente,
    DateTime CriadoEm,
    DateTime UltimoUsoEm,
    bool Atual);

public sealed record DadosTrocaSenha(
    [property: Required, StringLength(128)] string SenhaAtual,
    [property: Required, StringLength(128)] string NovaSenha);

public sealed record DadosExcluirConta(
    [property: Required, StringLength(128)] string Senha,
    [property: StringLength(30)] string? Codigo = null);

public sealed record DadosIniciarMfa([property: Required, StringLength(128)] string Senha);

public sealed record DadosAtivarMfa([property: Required, StringLength(10)] string Codigo);

public sealed record DadosDesativarMfa(
    [property: Required, StringLength(128)] string Senha,
    [property: Required, StringLength(30)] string Codigo);

public sealed record MfaIniciado(string Segredo, string Uri);

public sealed record MfaAtivado(IReadOnlyList<string> CodigosRecuperacao);
