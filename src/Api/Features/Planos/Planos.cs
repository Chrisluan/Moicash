using Api.Infra.Seguranca;
using Dados;

namespace Api.Features.Planos;

public sealed record UsoPlano(int Lancamentos, long AnexosBytes, int UsuariosExtras, int MoedasExtras);

public sealed record PlanoDoEspaco(
    string? Nome,
    long PrecoCentavos,
    DateOnly? VenceEm,
    bool Vencida,
    int? LancamentosMes,
    int? AnexosMb,
    int? UsuariosExtras,
    int? MoedasExtras,
    UsoPlano Uso);

public sealed class ServicoPlano(FinancasContexto contexto, SessaoAtual sessao, TimeProvider relogio)
{
    public async Task<PlanoDoEspaco> ObterAsync(CancellationToken cancelamento)
    {
        var tenantId = sessao.Membro.TenantId;
        var agora = relogio.GetUtcNow().UtcDateTime;
        var uso = new UsoPlano(
            await contexto.LancamentosNoMesAsync(tenantId, agora, cancelamento),
            await contexto.BytesDeAnexosAsync(cancelamento),
            await contexto.UsuariosExtrasAsync(agora, cancelamento),
            (await contexto.MoedasExtrasAsync(cancelamento)).Count);
        return await contexto.PlanoDoTenantAsync(tenantId, agora, cancelamento) is var (plano, venceEm, vencida)
            ? new PlanoDoEspaco(
                plano.Nome, plano.PrecoCentavos, venceEm, vencida, plano.LancamentosMes, plano.AnexosMb, plano.UsuariosExtras, plano.MoedasExtras, uso)
            : new PlanoDoEspaco(null, 0, null, false, null, null, null, null, uso);
    }
}

public static class Endpoints
{
    public static void MapearPlano(this IEndpointRouteBuilder rotas) =>
        rotas.MapGet("/plano", async (ServicoPlano servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ObterAsync(cancelamento))).WithTags("Planos");
}
