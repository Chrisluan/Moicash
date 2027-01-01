using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Api.Features.Cartoes;
using Api.Features.Lancamentos;
using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Cartoes;
using Dominio.Comum;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Relatorios;

public enum MotivoSimulacao
{
    FicaNegativo,
    JaFicaNegativo,
    LimiteInsuficiente,
    AbaixoDaReserva,
    ContaSemSaldo,
    SemHistorico,
    ParcelasAlemDaPrevisao,
    CartaoSemContaDePagamento,
}

public sealed record ConsultaSimulacao(
    Guid ContaId,
    long ValorCentavos,
    DateOnly? Data = null,
    [property: Range(1, SimulacaoCompra.MaximoParcelas)][property: DefaultValue(1)] int Parcelas = 1);

public sealed record MesSimulado(
    DateOnly Mes,
    long ParcelasCentavos,
    long SaldoSemCentavos,
    long SaldoComCentavos,
    long MenorSaldoComCentavos);

public sealed record ResultadoSimulacao(
    Veredito Veredito,
    IReadOnlyList<MotivoSimulacao> Motivos,
    string Moeda,
    long ReservaCentavos,
    long MaximoCentavos,
    DateOnly? APartirDe,
    long MenorSaldoSemCentavos,
    long MenorSaldoComCentavos,
    DateOnly DataMenorSaldo,
    DateOnly Ate,
    IReadOnlyList<MesSimulado> Meses);

public sealed record DisponivelParaGastar(
    string Moeda,
    long DisponivelCentavos,
    long ReservaCentavos,
    long MenorSaldoCentavos,
    DateOnly DataMenorSaldo,
    DateOnly Ate,
    bool CartaoSemContaDePagamento);

public sealed class ServicoSimulacao(
    FinancasContexto contexto,
    SessaoAtual sessao,
    CalendarioTenant calendario,
    ServicoFluxo fluxo,
    ServicoExtrato extrato,
    ServicoQuadros quadros)
{
    private const long ValorMaximo = 10_000_000_000_000;
    private const int MesesParaAdiar = 12;
    private static readonly TipoConta[] Disponiveis = [TipoConta.Corrente, TipoConta.Dinheiro, TipoConta.Poupanca];

    public async Task<ResultadoSimulacao> SimularAsync(ConsultaSimulacao consulta, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        await using var retrato = await contexto.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead, cancelamento);
        var hoje = await calendario.HojeAsync(cancelamento);
        var data = consulta.Data ?? hoje;
        if (consulta.ValorCentavos is <= 0 or > ValorMaximo)
        {
            throw ErroAplicacao.Invalido("valor_invalido", "Informe o valor da compra");
        }

        if (data < hoje || data > hoje.AddMonths(MesesParaAdiar))
        {
            throw ErroAplicacao.Invalido("data_invalida", "Escolha uma data de hoje até um ano à frente");
        }

        var conta = await contexto.Contas.AsNoTracking().SingleOrDefaultAsync(c => c.Id == consulta.ContaId, cancelamento);
        if (conta is null || !sessao.PodeLerConta(consulta.ContaId))
        {
            throw ErroAplicacao.NaoEncontrado();
        }

        var cartao = conta.Tipo == TipoConta.Cartao
            ? await quadros.Visiveis().AsNoTracking().SingleAsync(c => c.Id == conta.Id, cancelamento)
            : null;
        var caixa = await CaixaAsync(conta.Moeda, cancelamento);
        var pagadora = cartao is null ? conta.Id : cartao.ContaPagamentoId ?? Guid.Empty;
        if (!caixa.Contains(pagadora))
        {
            throw ErroAplicacao.Invalido(
                "conta_sem_caixa",
                cartao is null
                    ? "Escolha uma conta corrente, poupança ou dinheiro que entre no total"
                    : "Defina no cartão uma conta de pagamento que entre no total");
        }

        var limiteDaPrevisao = hoje.AddMonths(Recorrencia.MesesAFrente);
        var (saldos, reserva) = await fluxo.ProjetarCaixaAsync(hoje, limiteDaPrevisao, caixa, cancelamento);
        var parcelas = Parcelar(consulta, cartao, data);
        var avaliacao = SimulacaoCompra.Avaliar(saldos, hoje, parcelas, reserva);
        var veredito = avaliacao.Veredito;
        var motivos = new List<MotivoSimulacao>();
        var disponivel = cartao is null ? null : (await quadros.SituarAsync([cartao], cancelamento))[cartao.Id].DisponivelCentavos;
        var exigido = cartao?.TipoLimite == TipoLimite.Mensal ? parcelas[0].ValorCentavos : consulta.ValorCentavos;
        var semLimite = exigido > disponivel;

        if (veredito == Veredito.NaoPode)
        {
            motivos.Add(avaliacao.MenorSaldoSemCentavos < 0 ? MotivoSimulacao.JaFicaNegativo : MotivoSimulacao.FicaNegativo);
        }
        else if (veredito == Veredito.Atencao)
        {
            motivos.Add(MotivoSimulacao.AbaixoDaReserva);
        }

        if (semLimite)
        {
            veredito = Veredito.NaoPode;
            motivos.Add(MotivoSimulacao.LimiteInsuficiente);
        }

        if (veredito != Veredito.NaoPode && parcelas[0].Data <= limiteDaPrevisao)
        {
            var naData = (await extrato.CalcularSaldosAsync(parcelas[0].Data, cancelamento)).Contas.Single(s => s.ContaId == pagadora);
            if (naData.ProjetadoCentavos < parcelas[0].ValorCentavos)
            {
                veredito = Veredito.Atencao;
                motivos.Add(MotivoSimulacao.ContaSemSaldo);
            }
        }

        if (reserva == 0)
        {
            motivos.Add(MotivoSimulacao.SemHistorico);
        }

        if (parcelas[^1].Data > avaliacao.Ate)
        {
            motivos.Add(MotivoSimulacao.ParcelasAlemDaPrevisao);
        }

        if (await HaCartaoSemContaDePagamentoAsync(conta.Moeda, cancelamento))
        {
            motivos.Add(MotivoSimulacao.CartaoSemContaDePagamento);
        }

        var maximo = avaliacao.MaximoCentavos;
        if (disponivel is { } limite)
        {
            var doLimite = cartao!.TipoLimite == TipoLimite.Mensal ? limite * consulta.Parcelas : limite;
            maximo = Math.Clamp(doLimite, 0, maximo);
        }

        return new ResultadoSimulacao(
            veredito,
            motivos,
            conta.Moeda,
            reserva,
            maximo,
            veredito == Veredito.Pode || semLimite ? null : PrimeiraDataPossivel(consulta, cartao, data, hoje, saldos, reserva),
            avaliacao.MenorSaldoSemCentavos,
            avaliacao.MenorSaldoComCentavos,
            avaliacao.DataMenorSaldo,
            avaliacao.Ate,
            PorMes(saldos, hoje, avaliacao.Ate, parcelas));
    }

    /// <summary>O maior gasto, feito hoje, que não deixa nenhum dia previsto abaixo da reserva.</summary>
    public async Task<DisponivelParaGastar> DisponivelAsync(string moeda, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        var valida = Conta.ValidarMoeda(moeda);
        await using var retrato = await contexto.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead, cancelamento);
        var hoje = await calendario.HojeAsync(cancelamento);
        var caixa = await CaixaAsync(valida, cancelamento);
        var ate = hoje.AddMonths(SimulacaoCompra.MesesObservadosNoMinimo);
        var (saldos, reserva) = await fluxo.ProjetarCaixaAsync(hoje, ate, caixa, cancelamento);
        var menor = saldos.Min();
        return new DisponivelParaGastar(
            valida,
            Math.Max(0, menor - reserva),
            reserva,
            menor,
            hoje.AddDays(saldos.IndexOf(menor)),
            ate,
            await HaCartaoSemContaDePagamentoAsync(valida, cancelamento));
    }

    private async Task<List<Guid>> CaixaAsync(string moeda, CancellationToken cancelamento)
    {
        var legiveis = sessao.ContasLegiveis();
        return await contexto.Contas
            .Where(c => c.Moeda == moeda && c.IncluirNoTotal && !c.Arquivada && Disponiveis.Contains(c.Tipo))
            .Where(c => legiveis == null || legiveis.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(cancelamento);
    }

    private Task<bool> HaCartaoSemContaDePagamentoAsync(string moeda, CancellationToken cancelamento) =>
        quadros.Visiveis().AnyAsync(
            c => c.ContaPagamentoId == null && !c.Conta.Arquivada && c.Conta.Moeda == moeda, cancelamento);

    private static List<ParcelaSimulada> Parcelar(ConsultaSimulacao consulta, Cartao? cartao, DateOnly data) =>
        SimulacaoCompra.Parcelar(
            consulta.ValorCentavos,
            consulta.Parcelas,
            i => cartao is null ? data.AddMonths(i) : cartao.Vencimento(cartao.Ciclo(data).AddMonths(i)));

    private static DateOnly? PrimeiraDataPossivel(
        ConsultaSimulacao consulta,
        Cartao? cartao,
        DateOnly data,
        DateOnly hoje,
        List<long> saldos,
        long reserva)
    {
        for (var meses = 1; meses <= MesesParaAdiar; meses++)
        {
            var adiada = data.AddMonths(meses);
            var parcelas = Parcelar(consulta, cartao, adiada);
            if (SimulacaoCompra.Avaliar(saldos, hoje, parcelas, reserva).Veredito == Veredito.Pode)
            {
                return adiada;
            }
        }

        return null;
    }

    private static List<MesSimulado> PorMes(
        List<long> saldos,
        DateOnly hoje,
        DateOnly ate,
        IReadOnlyList<ParcelaSimulada> parcelas) =>
        Enumerable.Range(0, ate.DayNumber - hoje.DayNumber + 1)
            .Select(i => (Dia: hoje.AddDays(i), Saldo: saldos[i]))
            .GroupBy(d => Periodo.PrimeiroDia(d.Dia))
            .Select(mes =>
            {
                var com = mes.Select(d => d.Saldo - parcelas.Where(p => p.Data <= d.Dia).Sum(p => p.ValorCentavos)).ToList();
                return new MesSimulado(
                    mes.Key,
                    parcelas.Where(p => Periodo.PrimeiroDia(p.Data) == mes.Key).Sum(p => p.ValorCentavos),
                    mes.Last().Saldo,
                    com[^1],
                    com.Min());
            })
            .ToList();
}
