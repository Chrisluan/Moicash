using Api.Features.Lancamentos;
using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Trabalhos;
using Dados;
using Dominio.Acesso;
using Dominio.Anexos;
using Dominio.Comum;
using Dominio.Lancamentos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Anexos;

public sealed class ServicoAnexos(
    FinancasContexto contexto,
    SessaoAtual sessao,
    AcervoLancamentos acervo,
    ValidadorLancamento validador,
    ArmazemAnexos armazem)
{
    public async Task<AnexoResumo> IncluirAsync(Guid lancamentoId, IFormFile arquivo, Guid? id, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Escrita);
        if (arquivo.Length is 0 or > Anexo.TamanhoMaximo)
        {
            throw ErroAplicacao.Invalido("tamanho_invalido", $"Envie um arquivo de até {Anexo.TamanhoMaximo / (1024 * 1024)} MB");
        }

        await using var conteudo = arquivo.OpenReadStream();
        var tipo = await DetectarAsync(conteudo, cancelamento);
        var tenantId = sessao.Membro.TenantId;
        return await contexto.ComTravaAsync(
            tenantId,
            async () =>
            {
                var lancamento = await BuscarLancamentoAsync(lancamentoId, cancelamento);
                validador.ExigirEscrita(lancamento);
                if (lancamento.Anexos.Exists(a => a.Id == id))
                {
                    throw ErroAplicacao.Conflito("duplicado", "Este anexo já foi enviado");
                }

                if (lancamento.Anexos.Count >= Anexo.MaximoPorLancamento)
                {
                    throw ErroAplicacao.Conflito("anexos_demais", $"Cada lançamento aceita até {Anexo.MaximoPorLancamento} anexos");
                }

                var anexo = new Anexo
                {
                    TenantId = tenantId,
                    Id = id is { } informado && informado != Guid.Empty ? informado : Guid.CreateVersion7(),
                    LancamentoId = lancamentoId,
                    Nome = Anexo.LimparNome(arquivo.FileName),
                    TipoConteudo = tipo,
                    TamanhoBytes = arquivo.Length,
                };
                contexto.Anexos.Add(anexo);
                contexto.Tocar(lancamento);
                await contexto.SaveChangesAsync(cancelamento);
                await armazem.GravarAsync(tenantId, anexo.Id, conteudo, cancelamento);
                return AnexoResumo.De(anexo);
            },
            cancelamento);
    }

    public async Task<(Anexo Anexo, FileStream Conteudo)> AbrirAsync(Guid id, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        var anexo = await BuscarAsync(id, cancelamento);
        return (anexo, armazem.Abrir(anexo.TenantId, id) ?? throw ErroAplicacao.NaoEncontrado());
    }

    public async Task ExcluirAsync(Guid id, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Escrita);
        var tenantId = sessao.Membro.TenantId;
        await contexto.ComTravaAsync(
            tenantId,
            async () =>
            {
                var anexo = await BuscarAsync(id, cancelamento);
                var lancamento = await BuscarLancamentoAsync(anexo.LancamentoId, cancelamento);
                validador.ExigirEscrita(lancamento);
                contexto.Tocar(lancamento);
                contexto.Remove(anexo);
                return await contexto.SaveChangesAsync(cancelamento);
            },
            cancelamento);
        armazem.Apagar(tenantId, id);
    }

    private static async Task<string> DetectarAsync(Stream conteudo, CancellationToken cancelamento)
    {
        var inicio = new byte[TipoArquivo.BytesNecessarios];
        var lidos = await conteudo.ReadAtLeastAsync(inicio, inicio.Length, false, cancelamento);
        conteudo.Position = 0;
        return TipoArquivo.Detectar(inicio.AsSpan(0, lidos))
            ?? throw ErroAplicacao.Invalido("tipo_invalido", "Envie um PDF ou uma imagem PNG, JPEG ou WebP");
    }

    private async Task<Lancamento> BuscarLancamentoAsync(Guid id, CancellationToken cancelamento) =>
        await acervo.Visiveis().SingleOrDefaultAsync(l => l.Id == id, cancelamento) ?? throw ErroAplicacao.NaoEncontrado();

    private async Task<Anexo> BuscarAsync(Guid id, CancellationToken cancelamento)
    {
        var legiveis = sessao.ContasLegiveis();
        return await contexto.Anexos.SingleOrDefaultAsync(
            a => a.Id == id
                && contexto.Lancamentos.Any(l => l.Id == a.LancamentoId && (legiveis == null || legiveis.Contains(l.ContaId))),
            cancelamento) ?? throw ErroAplicacao.NaoEncontrado();
    }
}

public sealed class LimpezaAnexos(IServiceScopeFactory escopos, TimeProvider relogio, ILogger<LimpezaAnexos> log)
    : Rotina(escopos, relogio, log)
{
    private const int TamanhoLote = 200;

    protected override string Nome => "anexos";

    protected override TimeSpan Reserva => TimeSpan.FromHours(23);

    protected override Task<List<Guid>> TenantsAsync(IServiceProvider servicos, CancellationToken cancelamento) =>
        servicos.GetRequiredService<ConsultasGlobais>().TenantsComAnexoSemLancamentoAsync(cancelamento);

    protected override async Task ExecutarNoTenantAsync(IServiceProvider servicos, Guid tenantId, CancellationToken cancelamento)
    {
        var contexto = servicos.GetRequiredService<FinancasContexto>();
        var armazem = servicos.GetRequiredService<ArmazemAnexos>();
        while (true)
        {
            var anexos = await contexto.Anexos
                .Where(a => !contexto.Lancamentos.Any(l => l.Id == a.LancamentoId))
                .Take(TamanhoLote)
                .ToListAsync(cancelamento);
            if (anexos.Count == 0)
            {
                return;
            }

            contexto.RemoveRange(anexos);
            await contexto.SaveChangesAsync(cancelamento);
            anexos.ForEach(a => armazem.Apagar(tenantId, a.Id));
        }
    }
}

public static class Endpoints
{
    private const long TamanhoMaximoRequisicao = Anexo.TamanhoMaximo + (64 * 1024);

    public static void MapearAnexos(this IEndpointRouteBuilder rotas)
    {
        rotas.MapPost("/lancamentos/{id:guid}/anexos", async (
            Guid id,
            IFormFile arquivo,
            [FromForm] Guid? anexoId,
            ServicoAnexos servico,
            CancellationToken cancelamento) =>
        {
            var anexo = await servico.IncluirAsync(id, arquivo, anexoId, cancelamento);
            return TypedResults.Created($"/api/anexos/{anexo.Id}", anexo);
        }).WithTags("Anexos").DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(TamanhoMaximoRequisicao));
        rotas.MapGet("/anexos/{id:guid}", async (Guid id, ServicoAnexos servico, CancellationToken cancelamento) =>
        {
            var (anexo, conteudo) = await servico.AbrirAsync(id, cancelamento);
            return TypedResults.File(conteudo, anexo.TipoConteudo, anexo.Nome);
        }).WithTags("Anexos");
        rotas.MapDelete("/anexos/{id:guid}", async (Guid id, ServicoAnexos servico, CancellationToken cancelamento) =>
        {
            await servico.ExcluirAsync(id, cancelamento);
            return TypedResults.NoContent();
        }).WithTags("Anexos");
    }
}
