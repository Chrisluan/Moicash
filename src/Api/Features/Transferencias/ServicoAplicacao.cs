using System.ComponentModel.DataAnnotations;
using Api.Features.Lancamentos;
using Api.Features.Relatorios;
using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Dominio.Lancamentos;
using Dominio.Transferencias;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Transferencias;

public sealed record SugestaoTransferencia(
    Guid RegraId,
    string Nome,
    Guid ContaDestinoId,
    int? PercentualCentesimos,
    long ValorCentavos,
    bool JaAgendada);

public sealed record DadosAplicacao([property: Required, MinLength(1), MaxLength(100)] IReadOnlyList<Guid> RegraIds);

public sealed record ResultadoAplicacao(int Criadas, int Confirmadas);

public sealed record AcompanhamentoTransferencia(
    Guid RegraId,
    string Nome,
    Guid ContaOrigemId,
    Guid ContaDestinoId,
    string Moeda,
    long ConfirmadoCentavos,
    long AgendadoCentavos,
    long AcumuladoCentavos);

public sealed class ServicoAplicacao(
    FinancasContexto contexto,
    SessaoAtual sessao,
    ServicoTransferencias regras,
    AcervoLancamentos acervo,
    ValidadorLancamento validador,
    ServicoSituacao situacao,
    PrevisaoTransferencias previsao,
    TimeProvider relogio)
{
    public async Task<List<SugestaoTransferencia>> SugerirAsync(Guid entradaId, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Escrita);
        var entrada = await BuscarAsync(entradaId, cancelamento);
        return (await PendentesAsync(entrada, cancelamento)).ConvertAll(p => new SugestaoTransferencia(
            p.Regra.Id, p.Regra.Nome, p.Regra.ContaDestinoId, p.Regra.PercentualCentesimos, p.Valor, p.Agendada is not null));
    }

    public async Task<ResultadoAplicacao> AplicarAsync(Guid entradaId, DadosAplicacao dados, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Escrita);
        return await contexto.ComTravaAsync(
            sessao.Membro.TenantId,
            async () =>
            {
                var entrada = await BuscarAsync(entradaId, cancelamento);
                var ids = dados.RegraIds.Distinct().ToList();
                if (await regras.Permitidas().CountAsync(r => ids.Contains(r.Id), cancelamento) != ids.Count)
                {
                    throw ErroAplicacao.NaoEncontrado();
                }

                var escolhidas = (await PendentesAsync(entrada, cancelamento)).FindAll(p => ids.Contains(p.Regra.Id));
                foreach (var pendente in escolhidas)
                {
                    await AplicarAsync(entrada, pendente, cancelamento);
                }

                await contexto.SaveChangesAsync(cancelamento);
                var confirmadas = escolhidas.Count(p => p.Agendada is not null);
                return new ResultadoAplicacao(escolhidas.Count - confirmadas, confirmadas);
            },
            cancelamento);
    }

    public async Task<List<AcompanhamentoTransferencia>> AcompanharAsync(DateOnly de, DateOnly ate, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        var periodo = Periodo.Validar(de, ate);
        var somas = await (
            from g in contexto.TransferenciasGeradas
            join l in contexto.Lancamentos on g.LancamentoId equals l.Id
            where !l.Estornado && l.Data <= periodo.Ate
            group l by g.RegraId into grupo
            select new
            {
                RegraId = grupo.Key,
                Confirmado = grupo.Sum(l => l.Data >= periodo.De && l.ConfirmadoEm != null ? -l.ValorCentavos : 0L),
                Agendado = grupo.Sum(l => l.Data >= periodo.De && l.ConfirmadoEm == null ? -l.ValorCentavos : 0L),
                Acumulado = grupo.Sum(l => -l.ValorCentavos),
            }).ToDictionaryAsync(s => s.RegraId, cancelamento);
        var visiveis = await (
            from r in regras.Permitidas()
            join c in contexto.Contas on r.ContaOrigemId equals c.Id
            orderby r.Nome, r.Id
            select new { Regra = r, c.Moeda }).AsNoTracking().ToListAsync(cancelamento);
        var previstas = (await previsao.PreverAsync(cancelamento))
            .Where(t => t.DataOriginal <= periodo.Ate)
            .ToLookup(t => t.RegraId);
        return visiveis
            .Where(v => !v.Regra.Arquivada || somas.ContainsKey(v.Regra.Id))
            .Select(v => new AcompanhamentoTransferencia(
                v.Regra.Id,
                v.Regra.Nome,
                v.Regra.ContaOrigemId,
                v.Regra.ContaDestinoId,
                v.Moeda,
                somas.GetValueOrDefault(v.Regra.Id)?.Confirmado ?? 0,
                (somas.GetValueOrDefault(v.Regra.Id)?.Agendado ?? 0)
                    + previstas[v.Regra.Id].Where(t => t.DataOriginal >= periodo.De).Sum(t => t.ValorCentavos),
                (somas.GetValueOrDefault(v.Regra.Id)?.Acumulado ?? 0) + previstas[v.Regra.Id].Sum(t => t.ValorCentavos)))
            .ToList();
    }

    private async Task<Lancamento> BuscarAsync(Guid id, CancellationToken cancelamento) =>
        await acervo.Visiveis().SingleOrDefaultAsync(l => l.Id == id, cancelamento) ?? throw ErroAplicacao.NaoEncontrado();

    private async Task<List<Pendente>> PendentesAsync(Lancamento entrada, CancellationToken cancelamento)
    {
        var recebido = entrada.Estornado || entrada.EstornoDeId is not null
            ? 0
            : entrada.ItensAtivos.Where(i => i.Tipo == TipoItem.Receita).Sum(i => i.ValorCentavos);
        if (recebido <= 0)
        {
            return [];
        }

        var ativas = await regras.Permitidas().AsNoTracking()
            .Where(r => !r.Arquivada && r.ContaOrigemId == entrada.ContaId)
            .Where(r => contexto.Contas.Count(c => !c.Arquivada && (c.Id == r.ContaOrigemId || c.Id == r.ContaDestinoId)) == 2)
            .OrderBy(r => r.Nome).ThenBy(r => r.Id)
            .ToListAsync(cancelamento);
        var geradas = await contexto.TransferenciasGeradas.Where(g => g.EntradaId == entrada.Id).ToDictionaryAsync(g => g.RegraId, cancelamento);
        var ids = geradas.Values.Select(g => g.LancamentoId).ToList();
        var vivas = await acervo.Completos().Where(l => ids.Contains(l.Id)).ToDictionaryAsync(l => l.Id, cancelamento);
        var pendentes = new List<Pendente>();
        foreach (var regra in ativas.Where(r => PodeEscrever(r.ContaOrigemId) && PodeEscrever(r.ContaDestinoId)))
        {
            var gerada = geradas.GetValueOrDefault(regra.Id);
            var viva = gerada is null ? null : vivas.GetValueOrDefault(gerada.LancamentoId);
            var falta = viva is null || (viva.ConfirmadoEm is null && entrada.ConfirmadoEm is not null);
            if (falta && regra.Calcular(recebido) is > 0 and var valor)
            {
                pendentes.Add(new Pendente(regra, valor, gerada, viva));
            }
        }

        return pendentes;
    }

    private bool PodeEscrever(Guid contaId) => sessao.Membro.NivelNaConta(contaId) >= NivelAcesso.Escrita;

    private async Task AplicarAsync(Lancamento entrada, Pendente pendente, CancellationToken cancelamento)
    {
        var (regra, valor, gerada, agendada) = pendente;
        if (agendada is not null)
        {
            validador.ExigirEscrita(agendada);
            await situacao.ConfirmarAsync(agendada, new ConfirmacaoLancamento(entrada.DataEfetiva, -valor), cancelamento);
            return;
        }

        var agora = relogio.GetUtcNow().UtcDateTime;
        var modelo = new ModeloLancamento(
            regra.ContaOrigemId,
            regra.Nome,
            [new ModeloItem(TipoItem.Transferencia, -valor, ContaDestinoId: regra.ContaDestinoId)],
            null,
            null,
            null,
            []);
        var lancamento = acervo.Novo(null, await validador.ValidarAsync(modelo, null, cancelamento), agora);
        lancamento.Datar(entrada.DataPrevista, entrada.DataCompetencia);
        if (entrada.DataEfetiva is { } efetiva)
        {
            lancamento.Efetivar(efetiva, efetiva, agora);
        }

        if (gerada is null)
        {
            gerada = new TransferenciaGerada
            {
                TenantId = sessao.Membro.TenantId,
                Id = Guid.CreateVersion7(),
                RegraId = regra.Id,
                EntradaId = entrada.Id,
            };
            contexto.TransferenciasGeradas.Add(gerada);
        }

        gerada.LancamentoId = lancamento.Id;
        gerada.CriadoEm = agora;
    }

    private sealed record Pendente(TransferenciaProgramada Regra, long Valor, TransferenciaGerada? Gerada, Lancamento? Agendada);
}
