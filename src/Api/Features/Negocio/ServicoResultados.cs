using Api.Features.Relatorios;
using Api.Infra;
using Api.Infra.Planilhas;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Lancamentos;
using Dominio.Negocios;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Negocio;

public sealed record DreDoPeriodo(IReadOnlyList<DateOnly> Meses, IReadOnlyList<LinhaDre> Linhas);

public sealed record LinhaDfc(string Nome, long ValorCentavos);

public sealed record GrupoDfc(string Nome, long TotalCentavos, IReadOnlyList<LinhaDfc> Linhas);

public sealed record DfcDoPeriodo(long SaldoInicialCentavos, IReadOnlyList<GrupoDfc> Grupos, long VariacaoCentavos, long SaldoFinalCentavos);

public sealed record Indicadores(
    long ReceitaLiquidaCentavos,
    long ResultadoLiquidoCentavos,
    int? MargemBruta,
    int? MargemOperacional,
    int? MargemLiquida,
    int? CrescimentoReceita,
    int Vendas,
    long VendidoCentavos,
    long? TicketMedioCentavos,
    int? Conversao,
    long ReceberCentavos,
    long ReceberVencidoCentavos,
    int? Inadimplencia);

public sealed class ServicoResultados(
    FinancasContexto contexto,
    SessaoAtual sessao,
    RegistrosFinanceiros registros,
    CalendarioTenant calendario)
{
    private const string SemCategoria = "Sem categoria";
    private const string FaturasCartao = "Faturas de cartão pagas";

    public async Task<DreDoPeriodo> DreAsync(DateOnly de, DateOnly ate, bool somenteConfirmados, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        var periodo = Periodo.Meses(de, ate);
        return new DreDoPeriodo(periodo.PorMes(), (await MontarAsync(periodo, somenteConfirmados, cancelamento)).Linhas);
    }

    public async Task<DfcDoPeriodo> DfcAsync(DateOnly de, DateOnly ate, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        var periodo = Periodo.Validar(de, ate);
        await using var retrato = await contexto.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead, cancelamento);
        var legiveis = sessao.ContasLegiveis();
        var contas = await contexto.Contas.AsNoTracking().Where(c => c.Moeda == Conta.MoedaPadrao).ToDictionaryAsync(c => c.Id, cancelamento);
        var caixa = contas.Values
            .Where(c => c.Tipo is TipoConta.Corrente or TipoConta.Dinheiro or TipoConta.Poupanca)
            .Where(c => legiveis is null || legiveis.Contains(c.Id))
            .Select(c => c.Id)
            .ToList();
        var categorias = await CategoriasAsync(cancelamento);
        var movimentos = await MovimentosAsync(periodo, caixa, cancelamento);
        var linhas = movimentos
            .Select(m => Classificar(m, categorias, contas))
            .Where(l => l.Valor != 0)
            .GroupBy(l => (l.Atividade, l.Nome))
            .Select(g => (g.Key.Atividade, Linha: new LinhaDfc(g.Key.Nome, g.Sum(l => l.Valor))))
            .ToLookup(l => l.Atividade, l => l.Linha);
        var grupos = Enum.GetValues<AtividadeCaixa>()
            .Select(a => new GrupoDfc(NomeDe(a), linhas[a].Sum(l => l.ValorCentavos), linhas[a].OrderByDescending(l => Math.Abs(l.ValorCentavos)).ToList()))
            .ToList();
        var anteriores = de == DateOnly.MinValue
            ? []
            : await MovimentosAsync(new Periodo(DateOnly.MinValue, de.AddDays(-1)), caixa, cancelamento);
        var inicial = caixa.Sum(id => contas[id].SaldoInicialCentavos) + anteriores.Sum(m => m.Valor);
        var variacao = grupos.Sum(g => g.TotalCentavos);
        return new DfcDoPeriodo(inicial, grupos, variacao, inicial + variacao);
    }

    public async Task<Indicadores> IndicadoresAsync(DateOnly de, DateOnly ate, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        var periodo = Periodo.Meses(de, ate);
        var meses = periodo.PorMes().Count;
        var atual = await MontarAsync(periodo, false, cancelamento);
        var anterior = await MontarAsync(new Periodo(periodo.De.AddMonths(-meses), periodo.De.AddDays(-1)), false, cancelamento);
        var propostas = await contexto.Propostas
            .Where(p => p.Data >= periodo.De && p.Data <= periodo.Ate && p.Situacao != SituacaoProposta.Rascunho)
            .GroupBy(p => p.Situacao)
            .Select(g => new { g.Key, Quantidade = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Quantidade, cancelamento);
        var vendas = await contexto.Propostas
            .Where(p => p.VendidaEm >= periodo.De && p.VendidaEm <= periodo.Ate)
            .Select(p => p.TotalCentavos)
            .ToListAsync(cancelamento);
        var (receber, vencido) = await ReceberAsync(cancelamento);
        return new Indicadores(
            atual.ReceitaLiquidaCentavos,
            atual.ResultadoLiquidoCentavos,
            Razao(atual.LucroBrutoCentavos, atual.ReceitaLiquidaCentavos),
            Razao(atual.ResultadoOperacionalCentavos, atual.ReceitaLiquidaCentavos),
            Razao(atual.ResultadoLiquidoCentavos, atual.ReceitaLiquidaCentavos),
            Razao(atual.ReceitaLiquidaCentavos - anterior.ReceitaLiquidaCentavos, anterior.ReceitaLiquidaCentavos),
            vendas.Count,
            vendas.Sum(),
            vendas.Count == 0 ? null : vendas.Sum() / vendas.Count,
            Razao(propostas.GetValueOrDefault(SituacaoProposta.Vendida), propostas.Values.Sum()),
            receber,
            vencido,
            Razao(vencido, receber));
    }

    public async Task<Tabela> ExportarDreAsync(DateOnly de, DateOnly ate, CancellationToken cancelamento)
    {
        var dre = await DreAsync(de, ate, false, cancelamento);
        return new Tabela(
            "dre",
            ["Linha", .. dre.Meses.Select(m => m.ToString("MM/yyyy", System.Globalization.CultureInfo.InvariantCulture)), "Total"],
            dre.Linhas.Select(l => new object?[]
            {
                l.Tipo == TipoLinhaDre.Categoria ? $"    {l.Nome}" : l.Nome,
            }.Concat(l.PorMesCentavos.Append(l.TotalCentavos).Select(v => (object?)new Dinheiro(v))).ToArray()).ToList());
    }

    private static int? Razao(long parte, long todo) => todo <= 0 ? null : (int)Math.Clamp(Math.Round(parte * 10_000m / todo), int.MinValue, int.MaxValue);

    private static string NomeDe(AtividadeCaixa atividade) => atividade switch
    {
        AtividadeCaixa.Operacional => "Atividades operacionais",
        AtividadeCaixa.Investimento => "Atividades de investimento",
        _ => "Atividades de financiamento",
    };

    private static (AtividadeCaixa Atividade, string Nome, long Valor) Classificar(
        MovimentoCaixa movimento,
        Dictionary<Guid, Categoria> categorias,
        Dictionary<Guid, Conta> contas)
    {
        if (movimento.OutraContaId is not { } outra)
        {
            var categoria = movimento.CategoriaId is { } id ? categorias.GetValueOrDefault(id) : null;
            return (
                CalculoDre.Herdar(movimento.CategoriaId, categorias, c => c.Atividade) ?? AtividadeCaixa.Operacional,
                categoria?.Nome ?? SemCategoria,
                movimento.Valor);
        }

        return contas.GetValueOrDefault(outra)?.Tipo switch
        {
            TipoConta.Cartao => (AtividadeCaixa.Operacional, FaturasCartao, movimento.Valor),
            TipoConta.Passivo => (AtividadeCaixa.Financiamento, "Empréstimos e financiamentos", movimento.Valor),
            TipoConta.Investimento => (AtividadeCaixa.Investimento, "Aplicações e resgates", movimento.Valor),
            TipoConta.Ativo => (AtividadeCaixa.Investimento, "Compra e venda de bens", movimento.Valor),
            _ => (AtividadeCaixa.Investimento, "Transferências com outras contas", movimento.Valor),
        };
    }

    private async Task<Dre> MontarAsync(Periodo periodo, bool somenteConfirmados, CancellationToken cancelamento)
    {
        var meses = periodo.PorMes();
        var categorias = await CategoriasAsync(cancelamento);
        var somas = await registros.SomarPorMesAsync(
            new FiltroRegistros(periodo, Regime.Competencia, Conta.MoedaPadrao, somenteConfirmados), Agrupamento.Categoria, cancelamento);
        var parcelas = somas.GroupBy(s => s.Chave).SelectMany(g => new[]
        {
            Parcela(g.Key, g, TipoCategoria.Receita, s => s.Receitas, meses, categorias),
            Parcela(g.Key, g, TipoCategoria.Despesa, s => s.Despesas, meses, categorias),
        }).ToList();
        return CalculoDre.Montar(meses.Count, parcelas);
    }

    private static ParcelaDre Parcela(
        Guid? categoriaId,
        IEnumerable<SomaMensal> somas,
        TipoCategoria tipo,
        Func<SomaMensal, long> ler,
        List<DateOnly> meses,
        Dictionary<Guid, Categoria> categorias)
    {
        var porMes = somas.ToLookup(s => s.PrimeiroDia, ler);
        return new ParcelaDre(
            CalculoDre.Herdar(categoriaId, categorias, c => c.GrupoDre) ?? CalculoDre.Padrao(tipo),
            (categoriaId is { } id ? categorias.GetValueOrDefault(id)?.Nome : null) ?? SemCategoria,
            meses.ConvertAll(m => porMes[m].Sum()));
    }

    private Task<Dictionary<Guid, Categoria>> CategoriasAsync(CancellationToken cancelamento) =>
        contexto.Categorias.AsNoTracking().ToDictionaryAsync(c => c.Id, cancelamento);

    private async Task<List<MovimentoCaixa>> MovimentosAsync(Periodo periodo, List<Guid> caixa, CancellationToken cancelamento)
    {
        var itens =
            from i in contexto.LancamentoItens
            join l in contexto.Lancamentos on i.LancamentoId equals l.Id
            where l.ConfirmadoEm != null && l.Data >= periodo.De && l.Data <= periodo.Ate
            select new { Item = i, l.ContaId };
        var saidas = await itens
            .Where(x => caixa.Contains(x.ContaId))
            .Where(x => x.Item.ContaDestinoId == null || !caixa.Contains(x.Item.ContaDestinoId.Value))
            .GroupBy(x => new { x.Item.CategoriaId, x.Item.ContaDestinoId })
            .Select(g => new MovimentoCaixa(g.Key.CategoriaId, g.Key.ContaDestinoId, g.Sum(x => x.Item.ValorCentavos)))
            .ToListAsync(cancelamento);
        var entradas = await itens
            .Where(x => x.Item.ContaDestinoId != null && caixa.Contains(x.Item.ContaDestinoId.Value) && !caixa.Contains(x.ContaId))
            .GroupBy(x => x.ContaId)
            .Select(g => new MovimentoCaixa(null, g.Key, g.Sum(x => x.Item.ValorDestinoCentavos!.Value)))
            .ToListAsync(cancelamento);
        return [.. saidas, .. entradas];
    }

    private async Task<(long Receber, long Vencido)> ReceberAsync(CancellationToken cancelamento)
    {
        var hoje = await calendario.HojeAsync(cancelamento);
        var legiveis = sessao.ContasLegiveis();
        var abertos =
            from i in contexto.LancamentoItens
            join l in contexto.Lancamentos on i.LancamentoId equals l.Id
            join c in contexto.Contas on l.ContaId equals c.Id
            where l.ConfirmadoEm == null && i.Tipo == TipoItem.Receita && c.Moeda == Conta.MoedaPadrao
                && (legiveis == null || legiveis.Contains(c.Id))
            select new { i.ValorCentavos, l.DataPrevista };
        return (
            await abertos.SumAsync(a => a.ValorCentavos, cancelamento),
            await abertos.Where(a => a.DataPrevista < hoje).SumAsync(a => a.ValorCentavos, cancelamento));
    }

    private sealed record MovimentoCaixa(Guid? CategoriaId, Guid? OutraContaId, long Valor);
}
