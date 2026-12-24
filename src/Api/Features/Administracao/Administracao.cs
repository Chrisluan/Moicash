using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Comum;
using Dominio.Planos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Administracao;

public sealed record PlanoResumo(
    Guid Id,
    string Nome,
    long PrecoCentavos,
    int LancamentosMes,
    int AnexosMb,
    int UsuariosExtras,
    int MoedasExtras,
    bool Padrao);

public sealed record DadosPlano(
    [property: Required, StringLength(120, MinimumLength = 1)] string Nome,
    [property: Range(0, 100_000_000)] long PrecoCentavos,
    [property: Range(0, 1_000_000)] int LancamentosMes,
    [property: Range(0, 1_000_000)] int AnexosMb,
    [property: Range(0, 1_000)] int UsuariosExtras,
    [property: Range(0, 100)] int MoedasExtras,
    bool Padrao);

public sealed record DadosAssinatura(Guid? PlanoId, DateOnly? VenceEm = null);

public sealed record ConsultaEspacos(
    [property: StringLength(100)] string? Busca,
    Guid? Cursor,
    [property: Range(1, 100)][property: DefaultValue(50)] int Limite = 50);

public sealed partial class ServicoAdministracao(
    FinancasContexto contexto,
    Administradores administradores,
    ConsultasAdministrador consultas,
    SessaoAtual sessao,
    TimeProvider relogio,
    ILogger<ServicoAdministracao> log)
{
    public async Task<Pagina<EspacoAdministrado>> EspacosAsync(ConsultaEspacos consulta, CancellationToken cancelamento)
    {
        await administradores.ExigirAsync(cancelamento);
        var busca = string.IsNullOrWhiteSpace(consulta.Busca) ? null : consulta.Busca.Trim();
        var itens = await consultas.EspacosAsync(busca, consulta.Cursor, consulta.Limite + 1, cancelamento);
        return Pagina.Montar(itens, consulta.Limite, e => e.Id);
    }

    public async Task AssinarAsync(Guid tenantId, DadosAssinatura dados, CancellationToken cancelamento)
    {
        await administradores.ExigirAsync(cancelamento);
        if (!await contexto.Tenants.AnyAsync(t => t.Id == tenantId, cancelamento))
        {
            throw ErroAplicacao.NaoEncontrado();
        }

        var assinatura = await consultas.AssinaturaAsync(tenantId, cancelamento);
        if (dados.PlanoId is not { } planoId)
        {
            contexto.Assinaturas.RemoveRange(assinatura is null ? [] : [assinatura]);
        }
        else
        {
            if (!await contexto.Planos.AnyAsync(p => p.Id == planoId, cancelamento))
            {
                throw ErroAplicacao.Invalido("plano_invalido", "Este plano não existe");
            }

            assinatura ??= contexto.Assinaturas.Add(new Assinatura { TenantId = tenantId }).Entity;
            (assinatura.PlanoId, assinatura.VenceEm, assinatura.AtualizadoEm) = (planoId, dados.VenceEm, relogio.GetUtcNow().UtcDateTime);
        }

        await contexto.SaveChangesAsync(cancelamento);
        AssinaturaAlterada(tenantId, sessao.UsuarioId);
    }

    public async Task<List<PlanoResumo>> PlanosAsync(CancellationToken cancelamento)
    {
        await administradores.ExigirAsync(cancelamento);
        return await contexto.Planos.AsNoTracking().OrderBy(p => p.Ordem)
            .Select(p => new PlanoResumo(
                p.Id, p.Nome, p.PrecoCentavos, p.LancamentosMes, p.AnexosMb, p.UsuariosExtras, p.MoedasExtras, p.Padrao))
            .ToListAsync(cancelamento);
    }

    public async Task AlterarPlanoAsync(Guid id, DadosPlano dados, CancellationToken cancelamento)
    {
        await administradores.ExigirAsync(cancelamento);
        var planos = await contexto.Planos.ToListAsync(cancelamento);
        var plano = planos.Find(p => p.Id == id) ?? throw ErroAplicacao.NaoEncontrado();
        if (dados.Padrao)
        {
            planos.ForEach(p => p.Padrao = false);
        }

        (plano.Nome, plano.PrecoCentavos, plano.Padrao) = (dados.Nome.Trim(), dados.PrecoCentavos, dados.Padrao);
        (plano.LancamentosMes, plano.AnexosMb) = (dados.LancamentosMes, dados.AnexosMb);
        (plano.UsuariosExtras, plano.MoedasExtras) = (dados.UsuariosExtras, dados.MoedasExtras);
        await contexto.SaveChangesAsync(cancelamento);
        PlanoAlterado(id, sessao.UsuarioId);
    }

    [LoggerMessage(LogLevel.Information, "Assinatura do espaço {TenantId} alterada pelo administrador {UsuarioId}")]
    private partial void AssinaturaAlterada(Guid tenantId, Guid usuarioId);

    [LoggerMessage(LogLevel.Information, "Plano {PlanoId} alterado pelo administrador {UsuarioId}")]
    private partial void PlanoAlterado(Guid planoId, Guid usuarioId);
}

public static class Endpoints
{
    public static void MapearAdministracao(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/admin").WithTags("Administracao");
        grupo.MapGet("/espacos", async (
            [AsParameters] ConsultaEspacos consulta,
            ServicoAdministracao servico,
            CancellationToken cancelamento) => TypedResults.Ok(await servico.EspacosAsync(consulta, cancelamento)));
        grupo.MapPut("/espacos/{id:guid}/assinatura", async (
            Guid id,
            DadosAssinatura dados,
            ServicoAdministracao servico,
            CancellationToken cancelamento) =>
        {
            await servico.AssinarAsync(id, dados, cancelamento);
            return TypedResults.NoContent();
        });
        grupo.MapGet("/planos", async (ServicoAdministracao servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.PlanosAsync(cancelamento)));
        grupo.MapPut("/planos/{id:guid}", async (
            Guid id,
            DadosPlano dados,
            ServicoAdministracao servico,
            CancellationToken cancelamento) =>
        {
            await servico.AlterarPlanoAsync(id, dados, cancelamento);
            return TypedResults.NoContent();
        });
    }
}
