using System.ComponentModel.DataAnnotations;
using Dominio.Acesso;

namespace Api.Features.Membros;

public sealed record MembroResumo(
    Guid Id,
    long Rev,
    Guid UsuarioId,
    string Nome,
    string Email,
    Papel Papel,
    IReadOnlyDictionary<Modulo, NivelAcesso> Permissoes,
    IReadOnlyDictionary<Guid, NivelAcesso>? Contas);

public sealed record DadosMembro(
    Papel Papel,
    Dictionary<Modulo, NivelAcesso>? Permissoes = null,
    Dictionary<Guid, NivelAcesso>? Contas = null);

public sealed record DadosConvite(
    [property: Required, EmailAddress, StringLength(254)] string Email,
    Papel Papel,
    Dictionary<Modulo, NivelAcesso>? Permissoes = null,
    Dictionary<Guid, NivelAcesso>? Contas = null);

public sealed record ConviteResumo(Guid Id, string Email, Papel Papel, DateTime ExpiraEm);

public sealed record ConviteCriado(ConviteResumo Convite, string Token, bool EmailEnviado);

public sealed record DadosAceite([property: Required, StringLength(100)] string Token);
