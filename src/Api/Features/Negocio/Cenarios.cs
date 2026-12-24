using Api.Features.Cadastros;
using Api.Features.Lancamentos;
using Api.Features.Relatorios;
using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Negocios;

namespace Api.Features.Negocio;

public sealed record DadosCenario(
    string Nome,
    int MesesBase,
    int VariacaoReceitas = 0,
    int VariacaoDespesas = 0,
    long ReceitaExtraCentavos = 0,
    long DespesaExtraCentavos = 0,
    bool Arquivada = false,
    Guid? Id = null) : IDadosCadastro;

public sealed record CenarioResumo(
    Guid Id,
    long Rev,
    string Nome,
    int MesesBase,
    int VariacaoReceitas,
    int VariacaoDespesas,
    long ReceitaExtraCentavos,
    long DespesaExtraCentavos,
    bool Arquivada) : IResumoCadastro;

public sealed record ProjecaoCenario(
    long SaldoInicialCentavos,
    long ReceitaMediaCentavos,
    long DespesaMediaCentavos,
    IReadOnlyList<MesProjetado> Meses);

public sealed class ServicoCenarios(
    FinancasContexto contexto,
    SessaoAtual sessao,
    RegistrosFinanceiros registros,
    ServicoExtrato extrato,
    CalendarioTenant calendario) : ServicoCadastro<Cenario, DadosCenario, CenarioResumo>(contexto, sessao)
{
    public override bool PodeLer => Sessao.Nivel(Modulo.Metas) >= NivelAcesso.Leitura;

    protected override Modulo ModuloDono => Modulo.Metas;

    public override CenarioResumo Resumir(Cenario entidade) => new(
        entidade.Id,
        entidade.Rev,
        entidade.Nome,
        entidade.MesesBase,
        entidade.VariacaoReceitas,
        entidade.VariacaoDespesas,
        entidade.ReceitaExtraCentavos,
        entidade.DespesaExtraCentavos,
        entidade.Arquivada);

    public async Task<ProjecaoCenario> ProjetarAsync(Guid id, CancellationToken cancelamento)
    {
        Sessao.Exigir(Modulo.Metas, NivelAcesso.Leitura);
        Sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        var cenario = await BuscarAsync(id, cancelamento);
        var hoje = await calendario.HojeAsync(cancelamento);
        var mes = Periodo.PrimeiroDia(hoje);
        var somas = await registros.SomarPorMesAsync(
            new FiltroRegistros(new Periodo(mes.AddMonths(-cenario.MesesBase), mes.AddDays(-1)), Regime.Competencia, Conta.MoedaPadrao, true),
            null,
            cancelamento);
        var receitas = somas.Sum(s => s.Receitas) / cenario.MesesBase;
        var despesas = somas.Sum(s => s.Despesas) / cenario.MesesBase;
        var saldo = (await extrato.CalcularSaldosAsync(hoje, cancelamento)).Totais
            .Where(t => t.Moeda == Conta.MoedaPadrao)
            .Sum(t => t.ConfirmadoCentavos);
        return new ProjecaoCenario(saldo, receitas, despesas, cenario.Projetar(mes.AddMonths(1), saldo, receitas, despesas));
    }

    protected override Task PreencherAsync(Cenario entidade, DadosCenario dados, CancellationToken cancelamento)
    {
        entidade.Definir(
            dados.MesesBase, dados.VariacaoReceitas, dados.VariacaoDespesas, dados.ReceitaExtraCentavos, dados.DespesaExtraCentavos);
        return Task.CompletedTask;
    }

    protected override Task<bool> EmUsoAsync(Guid id, CancellationToken cancelamento) => Task.FromResult(false);
}
