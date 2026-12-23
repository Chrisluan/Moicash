using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Api.Infra.Web;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Lancamentos;

namespace Api.Features.Relatorios;

public enum Regime
{
    Competencia,
    Caixa,
}

public enum Agrupamento
{
    Categoria,
    Centro,
    Projeto,
    Contato,
    Tag,
    Conta,
}

public enum NomeRelatorio
{
    Totais,
    Evolucao,
    Itens,
    Fluxo,
    Pendencias,
    Balanco,
    Metas,
}

public sealed record Periodo(DateOnly De, DateOnly Ate)
{
    public const int MaximoMeses = 60;

    public static Periodo Validar(DateOnly de, DateOnly ate) =>
        ate >= de && de.Year > 1900 && ate <= de.AddMonths(MaximoMeses)
            ? new Periodo(de, ate)
            : throw ErroAplicacao.Invalido("periodo_invalido", "Escolha um período de até cinco anos");

    public static Periodo Dias(DateOnly de, DateOnly ate)
    {
        var valido = Validar(de, ate);
        return ate < de.AddYears(1)
            ? valido
            : throw ErroAplicacao.Invalido("periodo_invalido", "Escolha um período de até um ano");
    }

    public static Periodo Meses(DateOnly de, DateOnly ate)
    {
        var valido = Validar(de, ate);
        return new Periodo(PrimeiroDia(valido.De), PrimeiroDia(valido.Ate).AddMonths(1).AddDays(-1));
    }

    public static DateOnly PrimeiroDia(DateOnly data) => new(data.Year, data.Month, 1);

    public List<DateOnly> PorMes()
    {
        var meses = new List<DateOnly>();
        for (var mes = PrimeiroDia(De); mes <= Ate; mes = mes.AddMonths(1))
        {
            meses.Add(mes);
        }

        return meses;
    }
}

public sealed record ConsultaRelatorio(
    DateOnly De,
    DateOnly Ate,
    string? Regime,
    string? Agrupar,
    [property: DefaultValue(Conta.MoedaPadrao)] string Moeda = Conta.MoedaPadrao,
    bool SomenteConfirmados = false)
{
    public Agrupamento Agrupamento => EnumConsulta.Ler<Agrupamento>(Agrupar) ?? Relatorios.Agrupamento.Categoria;

    public FiltroRegistros ComoFiltro() => new(
        Periodo.Validar(De, Ate),
        EnumConsulta.Ler<Regime>(Regime) ?? Relatorios.Regime.Competencia,
        Conta.ValidarMoeda(Moeda),
        SomenteConfirmados);
}

public sealed record ConsultaItens(
    Guid? GrupoId,
    bool SemGrupo = false,
    string? Cursor = null,
    [property: Range(1, 200)][property: DefaultValue(50)] int Limite = 50);

public sealed record MesResumo(DateOnly Mes, long ReceitasCentavos, long DespesasCentavos, long ResultadoCentavos);

public sealed record GrupoResumo(
    Guid? Id,
    string Nome,
    long ReceitasCentavos,
    long DespesasCentavos,
    long ResultadoCentavos,
    IReadOnlyList<long> PorMesCentavos);

public sealed record ResumoPeriodo(
    string Moeda,
    long ReceitasCentavos,
    long DespesasCentavos,
    long ResultadoCentavos,
    IReadOnlyList<MesResumo> Meses,
    IReadOnlyList<GrupoResumo> Grupos);

public sealed record LinhaItem(
    Guid Id,
    Guid LancamentoId,
    DateOnly Data,
    string Descricao,
    Guid ContaId,
    Guid? CategoriaId,
    Guid? ContatoId,
    TipoItem Tipo,
    long ValorCentavos,
    bool Confirmado);

public sealed record PaginaItens(IReadOnlyList<LinhaItem> Itens, string? Proximo);

public sealed record MesFluxo(
    DateOnly Mes,
    long ReceitasCentavos,
    long DespesasCentavos,
    long FaturasCentavos,
    long TransferenciasCentavos,
    long SaldoCentavos);

public sealed record FluxoCaixa(string Moeda, long SaldoInicialCentavos, long SaldoFinalCentavos, IReadOnlyList<MesFluxo> Meses);

public sealed record DiaFluxo(DateOnly Data, long MovimentoCentavos, long SaldoCentavos);

public sealed record FluxoDiario(
    string Moeda,
    DateOnly Hoje,
    long MinimoCentavos,
    long SaldoInicialCentavos,
    long SaldoFinalCentavos,
    IReadOnlyList<DiaFluxo> Dias);

public sealed record ContaBalanco(Guid Id, string Nome, TipoConta Tipo, long SaldoCentavos);

public sealed record Balanco(
    string Moeda,
    DateOnly Data,
    IReadOnlyList<ContaBalanco> Ativos,
    IReadOnlyList<ContaBalanco> Passivos,
    long TotalAtivosCentavos,
    long TotalPassivosCentavos,
    long PatrimonioCentavos);

public sealed record ConsultaPendencias(
    DateOnly? Ate,
    [property: StringLength(3)] string? Moeda,
    string? Cursor,
    [property: Range(1, 200)][property: DefaultValue(50)] int Limite = 50,
    DateOnly? De = null);

public sealed record LinhaPendencia(
    Guid Id,
    Guid? LancamentoId,
    Guid? CartaoId,
    DateOnly Data,
    bool Vencida,
    string Descricao,
    Guid ContaId,
    Guid? ContatoId,
    string Moeda,
    long ValorCentavos);

public sealed record TotalPendencias(
    string Moeda,
    int QuantidadeVencidas,
    int QuantidadeAVencer,
    long PagarVencidoCentavos,
    long PagarAVencerCentavos,
    long ReceberVencidoCentavos,
    long ReceberAVencerCentavos);

public sealed record Pendencias(
    DateOnly Ate,
    IReadOnlyList<TotalPendencias> Totais,
    IReadOnlyList<LinhaPendencia> Itens,
    string? Proximo);
