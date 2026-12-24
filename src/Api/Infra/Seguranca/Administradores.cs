using Api.Infra.Email;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;

namespace Api.Infra.Seguranca;

public sealed class Administradores(IConfiguration configuracao, IEnviadorEmail email, FinancasContexto contexto, SessaoAtual sessao)
{
    private readonly HashSet<string> enderecos = (configuracao["ADMIN_EMAILS"] ?? string.Empty)
        .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(Usuario.NormalizarEmail)
        .ToHashSet(StringComparer.Ordinal);

    public bool Inclui(Usuario usuario) =>
        enderecos.Contains(usuario.Email) && (usuario.EmailConfirmadoEm is not null || email.UrlApp is null);

    public async Task ExigirAsync(CancellationToken cancelamento)
    {
        var id = sessao.UsuarioId;
        if (!Inclui(await contexto.Usuarios.AsNoTracking().SingleAsync(u => u.Id == id, cancelamento)))
        {
            throw ErroAplicacao.NaoEncontrado();
        }
    }
}
