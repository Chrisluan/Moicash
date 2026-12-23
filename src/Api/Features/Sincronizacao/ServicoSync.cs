using System.Data;
using System.Text.Json;
using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Comum;
using Dominio.Sincronizacao;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Api.Features.Sincronizacao;

public sealed class ServicoSync(
    FinancasContexto contexto,
    SessaoAtual sessao,
    IEnumerable<IEntidadeSync> entidades,
    IOptions<JsonOptions> json,
    TimeProvider relogio)
{
    private readonly JsonSerializerOptions opcoesJson = json.Value.SerializerOptions;

    public async Task<RespostaMudancas> MudancasAsync(ConsultaMudancas consulta, CancellationToken cancelamento)
    {
        var membro = sessao.Membro;
        if (consulta.Desde > 0 && consulta.Permissao != membro.PermissaoVersao)
        {
            return new RespostaMudancas([], 0, true, membro.PermissaoVersao, true);
        }

        await using var retrato = await contexto.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancelamento);
        var rev = await contexto.Tenants.Where(t => t.Id == membro.TenantId).Select(t => t.Rev).SingleAsync(cancelamento);
        var mudancas = new List<Mudanca>();
        foreach (var entidade in entidades.Where(e => e.PodeLer))
        {
            mudancas.AddRange(await entidade.MudancasAsync(consulta.Desde, consulta.Limite + 1, cancelamento));
        }

        var temMais = mudancas.Count > consulta.Limite;
        var pagina = mudancas.OrderBy(m => m.Rev).Take(consulta.Limite).ToList();
        return new RespostaMudancas(pagina, temMais ? pagina[^1].Rev : rev, temMais, membro.PermissaoVersao, false);
    }

    public async Task<RespostaLote> AplicarAsync(LoteSync lote, CancellationToken cancelamento)
    {
        _ = sessao.Membro;
        var resultados = new List<ResultadoSync>();
        foreach (var operacao in lote.Operacoes)
        {
            resultados.Add(await ProcessarAsync(operacao, cancelamento));
        }

        return new RespostaLote(resultados);
    }

    private async Task<ResultadoSync> ProcessarAsync(OperacaoSync operacao, CancellationToken cancelamento)
    {
        contexto.ChangeTracker.Clear();
        await using (var transacao = await contexto.IniciarComTravaAsync(sessao.Membro.TenantId, cancelamento))
        {
            if (await GuardadoAsync(operacao.OpId, cancelamento) is { } guardado)
            {
                return guardado;
            }

            try
            {
                var atual = await Entidade(operacao).AplicarAsync(operacao, cancelamento);
                var aplicada = new ResultadoSync(operacao.OpId, EstadoSync.Aplicada, null, null, atual);
                await GuardarAsync(aplicada, cancelamento);
                await transacao.CommitAsync(cancelamento);
                return aplicada;
            }
            catch (Exception erro) when (TratadorErros.Traduzir(erro) is not null)
            {
                await transacao.RollbackAsync(cancelamento);
                return await RegistrarRecusaAsync(operacao, TratadorErros.Traduzir(erro)!, cancelamento);
            }
        }
    }

    private async Task<ResultadoSync> RegistrarRecusaAsync(
        OperacaoSync operacao,
        ErroAplicacao erro,
        CancellationToken cancelamento)
    {
        contexto.ChangeTracker.Clear();
        await using var transacao = await contexto.IniciarComTravaAsync(sessao.Membro.TenantId, cancelamento);
        if (await GuardadoAsync(operacao.OpId, cancelamento) is { } guardado)
        {
            return guardado;
        }

        var entidade = entidades.SingleOrDefault(e => e.Nome == operacao.Entidade && e.PodeLer);
        var atual = entidade is null ? null : await entidade.AtualAsync(operacao.Id, cancelamento);
        var resultado = new ResultadoSync(operacao.OpId, EstadoDe(operacao, erro, atual), erro.Codigo, erro.Message, atual?.Dados);
        await GuardarAsync(resultado, cancelamento);
        await transacao.CommitAsync(cancelamento);
        return resultado;
    }

    private static EstadoSync EstadoDe(OperacaoSync operacao, ErroAplicacao erro, Mudanca? atual)
    {
        var excluidoNoServidor = erro.Tipo == TipoErro.NaoEncontrado && atual is not null;
        if (excluidoNoServidor && operacao.Acao == AcaoSync.Excluir)
        {
            return EstadoSync.Aplicada;
        }

        return excluidoNoServidor || erro.Tipo == TipoErro.RevDivergente ? EstadoSync.Conflito : EstadoSync.Rejeitada;
    }

    private IEntidadeSync Entidade(OperacaoSync operacao) =>
        entidades.SingleOrDefault(e => e.Nome == operacao.Entidade)
        ?? throw ErroAplicacao.Invalido("entidade_desconhecida", "Entidade desconhecida");

    private async Task<ResultadoSync?> GuardadoAsync(Guid opId, CancellationToken cancelamento)
    {
        var texto = await contexto.SyncOperacoes.Where(o => o.Id == opId).Select(o => o.Resultado).SingleOrDefaultAsync(cancelamento);
        return texto is null ? null : JsonSerializer.Deserialize<ResultadoSync>(texto, opcoesJson);
    }

    private Task<int> GuardarAsync(ResultadoSync resultado, CancellationToken cancelamento)
    {
        contexto.SyncOperacoes.Add(new SyncOperacao
        {
            Id = resultado.OpId,
            Resultado = JsonSerializer.Serialize(resultado, opcoesJson),
            CriadoEm = relogio.GetUtcNow().UtcDateTime,
        });
        return contexto.SaveChangesAsync(cancelamento);
    }
}
