using System.Globalization;
using Api.Features.Lancamentos;
using Api.Features.Relatorios;
using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Cartoes;
using Dominio.Comum;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Cartoes;

public sealed class ServicoFaturas(
    FinancasContexto contexto,
    SessaoAtual sessao,
    ServicoQuadros quadros,
    AtribuidorFaturas atribuidor,
    AcervoLancamentos acervo,
    ValidadorLancamento validador,
    CalendarioTenant calendario,
    TimeProvider relogio)
{
    private const int MesesConsultaveis = 60;

    public async Task<PaginaFaturas> ListarAsync(Guid cartaoId, ConsultaFaturas consulta, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        var cartao = await BuscarAsync(cartaoId, cancelamento);
        var faturas = await ResumirAsync(cartao, null, cancelamento);
        var restantes = faturas.Where(f => consulta.De == null || f.Competencia >= Cartao.Mes(consulta.De.Value)).ToList();
        return new PaginaFaturas(
            restantes.Take(consulta.Limite).ToList(),
            restantes.Count > consulta.Limite ? restantes[consulta.Limite].Competencia : null);
    }

    public async Task<List<FaturaResumo>> ListarPeriodoAsync(ConsultaPeriodo consulta, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        var periodo = Periodo.Validar(consulta.De, consulta.Ate);
        var hoje = await calendario.HojeAsync(cancelamento);
        var limite = Cartao.Mes(hoje).AddMonths(MesesConsultaveis);
        var ate = Cartao.Mes(periodo.Ate);
        var cartoes = await quadros.Visiveis().AsNoTracking()
            .Where(c => !c.Conta.Arquivada)
            .OrderBy(c => c.Conta.Nome)
            .ThenBy(c => c.Id)
            .ToListAsync(cancelamento);
        var montados = await quadros.MontarAsync(cartoes, ate < limite ? ate : limite, cancelamento);
        return cartoes
            .SelectMany(c => FaturaResumo.Listar(c.Id, montados[c.Id], c.Ciclo(hoje)))
            .Where(f => f.Vencimento >= periodo.De && f.Vencimento <= periodo.Ate)
            .ToList();
    }

    public async Task<FaturaResumo> ObterAsync(Guid cartaoId, DateOnly competencia, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        return await ObterAsync(await BuscarAsync(cartaoId, cancelamento), Cartao.Mes(competencia), cancelamento);
    }

    public Task<FaturaResumo> FecharAsync(Guid cartaoId, DateOnly mes, DadosFechamento dados, CancellationToken cancelamento) => GravarAsync(
        cartaoId,
        mes,
        async (cartao, resumo) =>
        {
            if (resumo.Estado == EstadoFatura.Fechada)
            {
                throw ErroAplicacao.Conflito("fatura_fechada", "Esta fatura já está fechada");
            }

            if (!resumo.PodeFechar)
            {
                throw ErroAplicacao.Conflito("fatura_fora_de_ordem", "Feche as faturas em ordem, até a atual");
            }

            await ExigirAnteriorSemPendenciaAsync(cartao, resumo.Competencia, cancelamento);
            if (dados.ValorCentavos != resumo.TotalCentavos)
            {
                throw ErroAplicacao.Conflito("valor_divergente", "O valor informado é diferente do total dos lançamentos da fatura");
            }

            var fatura = await ObterFaturaAsync(cartao, resumo.Competencia, cancelamento);
            await ReconhecerAsync(cartao, fatura, cancelamento);
            fatura.Estado = EstadoFatura.Fechada;
            fatura.TotalCentavos = resumo.TotalCentavos;
            if (dados.AgendarPagamento && resumo.AgendadoCentavos == 0 && resumo.RestanteCentavos > 0)
            {
                await AgendarAsync(cartao, fatura, resumo.RestanteCentavos, cancelamento);
            }
        },
        cancelamento);

    public Task<FaturaResumo> ReabrirAsync(Guid cartaoId, DateOnly mes, CancellationToken cancelamento) => GravarAsync(
        cartaoId,
        mes,
        async (cartao, resumo) =>
        {
            if (!resumo.PodeReabrir)
            {
                throw ErroAplicacao.Conflito("fatura_fora_de_ordem", "Só é possível reabrir a última fatura fechada");
            }

            var fatura = await ObterFaturaAsync(cartao, resumo.Competencia, cancelamento);
            fatura.Estado = EstadoFatura.Aberta;
            fatura.TotalCentavos = null;
        },
        cancelamento);

    private async Task<FaturaResumo> GravarAsync(
        Guid cartaoId,
        DateOnly mes,
        Func<Cartao, FaturaResumo, Task> acao,
        CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Escrita);
        return await contexto.ComTravaAsync(
            sessao.Membro.TenantId,
            async () =>
            {
                var cartao = await BuscarAsync(cartaoId, cancelamento);
                sessao.ExigirEscritaNaConta(cartaoId);
                var competencia = Cartao.Mes(mes);
                await acao(cartao, await ObterAsync(cartao, competencia, cancelamento));
                await contexto.SaveChangesAsync(cancelamento);
                return await ObterAsync(cartao, competencia, cancelamento);
            },
            cancelamento);
    }

    private async Task<Cartao> BuscarAsync(Guid id, CancellationToken cancelamento) =>
        await quadros.Visiveis().SingleOrDefaultAsync(c => c.Id == id, cancelamento) ?? throw ErroAplicacao.NaoEncontrado();

    private async Task<FaturaResumo> ObterAsync(Cartao cartao, DateOnly competencia, CancellationToken cancelamento)
    {
        var limite = cartao.Ciclo(await calendario.HojeAsync(cancelamento)).AddMonths(MesesConsultaveis);
        var faturas = await ResumirAsync(cartao, competencia < limite ? competencia : limite, cancelamento);
        return faturas.SingleOrDefault(f => f.Competencia == competencia) ?? throw ErroAplicacao.NaoEncontrado();
    }

    private async Task<List<FaturaResumo>> ResumirAsync(Cartao cartao, DateOnly? ate, CancellationToken cancelamento)
    {
        var atual = cartao.Ciclo(await calendario.HojeAsync(cancelamento));
        return FaturaResumo.Listar(cartao.Id, await quadros.MontarAsync(cartao, ate, cancelamento), atual);
    }

    private async Task<Fatura> ObterFaturaAsync(Cartao cartao, DateOnly competencia, CancellationToken cancelamento)
    {
        await contexto.Faturas.Where(f => f.ContaId == cartao.Id).LoadAsync(cancelamento);
        return atribuidor.Obter(cartao, competencia);
    }

    private async Task ExigirAnteriorSemPendenciaAsync(Cartao cartao, DateOnly competencia, CancellationToken cancelamento)
    {
        var anterior = competencia.AddMonths(-1);
        if (await contexto.Lancamentos.AnyAsync(
            l => l.ContaId != cartao.Id
                && l.ConfirmadoEm == null
                && l.Fatura!.ContaId == cartao.Id
                && l.Fatura.Competencia == anterior,
            cancelamento))
        {
            throw ErroAplicacao.Conflito(
                "pagamento_pendente", "Confirme ou exclua o pagamento pendente da fatura anterior antes de fechar esta");
        }
    }

    private async Task ReconhecerAsync(Cartao cartao, Fatura fatura, CancellationToken cancelamento)
    {
        var hoje = await calendario.HojeAsync(cancelamento);
        var agora = relogio.GetUtcNow().UtcDateTime;
        var compras = await contexto.Lancamentos
            .Where(l => l.FaturaId == fatura.Id && l.ContaId == cartao.Id && l.ConfirmadoEm == null)
            .ToListAsync(cancelamento);
        compras.ForEach(c => c.Efetivar(c.DataPrevista < hoje ? c.DataPrevista : hoje, hoje, agora));
    }

    private async Task AgendarAsync(Cartao cartao, Fatura fatura, long valor, CancellationToken cancelamento)
    {
        var contaId = cartao.ContaPagamentoId
            ?? throw ErroAplicacao.Invalido("conta_pagamento_ausente", "Informe a conta de pagamento no cadastro do cartão");
        var mes = fatura.Competencia.ToString("MM/yyyy", CultureInfo.InvariantCulture);
        var modelo = new ModeloLancamento(
            contaId,
            $"Fatura {cartao.Conta.Nome} {mes}",
            [new ModeloItem(TipoItem.Transferencia, -valor, ContaDestinoId: cartao.Id)],
            null,
            null,
            null,
            []);
        var pagamento = acervo.Novo(
            null, await validador.ValidarAsync(modelo, null, cancelamento), relogio.GetUtcNow().UtcDateTime);
        pagamento.Datar(fatura.Vencimento, fatura.Vencimento);
        pagamento.DefinirFatura(fatura, true);
    }
}
