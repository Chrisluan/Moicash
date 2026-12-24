using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Fechamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Fechamentos;

public sealed record DadosFechamentoCaixa(DateOnly? Ate);

public sealed record FechamentoCaixa(DateOnly? Ate, DateTime? AlteradoEm);

public sealed class ServicoFechamento(FinancasContexto contexto, SessaoAtual sessao, CalendarioTenant calendario)
{
    public async Task<FechamentoCaixa> ObterAsync(CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        return Resumir(await contexto.Fechamentos.AsNoTracking().SingleOrDefaultAsync(cancelamento));
    }

    public Task<FechamentoCaixa> DefinirAsync(DadosFechamentoCaixa dados, CancellationToken cancelamento)
    {
        sessao.ExigirAdministrador();
        var tenantId = sessao.Membro.TenantId;
        return contexto.ComTravaAsync(
            tenantId,
            async () =>
            {
                var fechamento = await contexto.Fechamentos.SingleOrDefaultAsync(cancelamento);
                if (fechamento is null)
                {
                    fechamento = new Fechamento { TenantId = tenantId, Id = tenantId };
                    contexto.Fechamentos.Add(fechamento);
                }

                fechamento.Definir(dados.Ate, await calendario.HojeAsync(cancelamento));
                await contexto.SaveChangesAsync(cancelamento);
                return Resumir(fechamento);
            },
            cancelamento);
    }

    private static FechamentoCaixa Resumir(Fechamento? fechamento) => new(fechamento?.Ate, fechamento?.AtualizadoEm);
}

public static class Endpoints
{
    public static void MapearFechamentos(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/fechamento").WithTags("Fechamento");
        grupo.MapGet("/", async (ServicoFechamento servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ObterAsync(cancelamento)));
        grupo.MapPut("/", async (DadosFechamentoCaixa dados, ServicoFechamento servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.DefinirAsync(dados, cancelamento)));
    }
}
