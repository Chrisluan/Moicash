using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Cambios;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Cambios;

public sealed record DadosCambio(string Moeda, DateOnly Data, string Valor);

public sealed record CambioResumo(Guid Id, string Moeda, DateOnly Data, string Valor);

public sealed class ServicoCambios(FinancasContexto contexto, SessaoAtual sessao)
{
    private const int MaximoListado = 100;

    public async Task<List<CambioResumo>> ListarAsync(CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        var cambios = await contexto.Cambios.AsNoTracking()
            .OrderByDescending(c => c.Data).ThenBy(c => c.Moeda)
            .Take(MaximoListado)
            .ToListAsync(cancelamento);
        return cambios.ConvertAll(Resumir);
    }

    public Task<CambioResumo> DefinirAsync(DadosCambio dados, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Cadastros, NivelAcesso.Escrita);
        var novo = new Cambio { TenantId = sessao.Membro.TenantId, Id = Guid.CreateVersion7() };
        novo.Definir(dados.Moeda, dados.Data, dados.Valor);
        return contexto.ComTravaAsync(
            novo.TenantId,
            async () =>
            {
                var cambio = await contexto.Cambios.SingleOrDefaultAsync(c => c.Moeda == novo.Moeda && c.Data == novo.Data, cancelamento)
                    ?? contexto.Cambios.Add(novo).Entity;
                cambio.Valor = novo.Valor;
                await contexto.SaveChangesAsync(cancelamento);
                return Resumir(cambio);
            },
            cancelamento);
    }

    public async Task ExcluirAsync(Guid id, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Cadastros, NivelAcesso.Escrita);
        contexto.Cambios.Remove(
            await contexto.Cambios.SingleOrDefaultAsync(c => c.Id == id, cancelamento) ?? throw ErroAplicacao.NaoEncontrado());
        await contexto.SaveChangesAsync(cancelamento);
    }

    private static CambioResumo Resumir(Cambio cambio) => new(cambio.Id, cambio.Moeda, cambio.Data, cambio.ValorEmTexto());
}

public static class Endpoints
{
    public static void MapearCambios(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/cambios").WithTags("Cambios");
        grupo.MapGet("/", async (ServicoCambios servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ListarAsync(cancelamento)));
        grupo.MapPut("/", async (DadosCambio dados, ServicoCambios servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.DefinirAsync(dados, cancelamento)));
        grupo.MapDelete("/{id:guid}", async (Guid id, ServicoCambios servico, CancellationToken cancelamento) =>
        {
            await servico.ExcluirAsync(id, cancelamento);
            return TypedResults.NoContent();
        });
    }
}
