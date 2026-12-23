using System.Globalization;
using Api.Features.Lancamentos;
using Api.Features.Metas;
using Api.Infra.Planilhas;
using Dominio.Comum;
using Dominio.Lancamentos;

namespace Api.Features.Relatorios;

public sealed class ServicoExportacao(
    ServicoRelatorios relatorios,
    ServicoFluxo fluxo,
    ServicoPendencias pendencias,
    ServicoAcompanhamento acompanhamento,
    ServicoLancamentos lancamentos,
    NomesCadastros nomes)
{
    public const string ColunaNumero = "Número do lançamento";

    private const int MaximoLinhas = 20_000;
    private const int LimitePagina = 200;

    public async Task<Tabela> ExportarAsync(NomeRelatorio relatorio, ConsultaRelatorio consulta, CancellationToken cancelamento) =>
        relatorio switch
        {
            NomeRelatorio.Totais => Totais(await relatorios.ResumirAsync(consulta, cancelamento)),
            NomeRelatorio.Evolucao => Evolucao(await relatorios.ResumirAsync(consulta, cancelamento)),
            NomeRelatorio.Itens => await ItensAsync(consulta, cancelamento),
            NomeRelatorio.Fluxo => Fluxo(await fluxo.CalcularAsync(consulta.De, consulta.Ate, consulta.Moeda, cancelamento)),
            NomeRelatorio.Pendencias => await PendenciasAsync(consulta, cancelamento),
            NomeRelatorio.Balanco => Balanco(await relatorios.BalancoAsync(consulta.Ate, consulta.Moeda, cancelamento)),
            _ => Metas(await acompanhamento.AcompanharAsync(consulta.De, consulta.Ate, cancelamento)),
        };

    public async Task<Tabela> LancamentosAsync(ConsultaLancamentos consulta, CancellationToken cancelamento)
    {
        var linhas = await lancamentos.ListarTodosAsync(consulta, MaximoLinhas, cancelamento);
        var contas = await nomes.LerAsync(Agrupamento.Conta, cancelamento);
        var categorias = await nomes.LerAsync(Agrupamento.Categoria, cancelamento);
        var centros = await nomes.LerAsync(Agrupamento.Centro, cancelamento);
        var projetos = await nomes.LerAsync(Agrupamento.Projeto, cancelamento);
        var contatos = await nomes.LerAsync(Agrupamento.Contato, cancelamento);
        var tags = await nomes.LerAsync(Agrupamento.Tag, cancelamento);
        return new Tabela(
            "lancamentos",
            [
                "Vencimento", "Efetivação", "Competência", "Descrição", "Conta", "Tipo", "Categoria", "Centro", "Projeto",
                "Contato", "Conta de destino", "Tags", "Situação", "Valor", "Observação",
                "Valor de destino", ColunaNumero,
            ],
            linhas.SelectMany((l, posicao) => l.Itens.Select(i => new object?[]
            {
                l.DataPrevista,
                l.DataEfetiva,
                l.DataCompetencia,
                l.Descricao,
                Nome(contas, l.ContaId),
                i.Tipo,
                Nome(categorias, i.CategoriaId),
                Nome(centros, i.CentroId),
                Nome(projetos, i.ProjetoId),
                Nome(contatos, l.ContatoId),
                Nome(contas, i.ContaDestinoId),
                string.Join(", ", l.TagIds.Select(t => Nome(tags, t))),
                l.Status,
                new Dinheiro(i.ValorCentavos),
                l.Observacao,
                i.ValorDestinoCentavos is { } destino ? new Dinheiro(destino) : null,
                posicao + 1,
            })).ToList());
    }

    private static string? Nome(Dictionary<Guid, string> nomes, Guid? id) => id is { } chave ? nomes.GetValueOrDefault(chave) : null;

    private static string Mes(DateOnly data) => data.ToString("MM/yyyy", CultureInfo.InvariantCulture);

    private static Tabela Totais(ResumoPeriodo resumo) => new(
        "totais",
        ["Grupo", "Receitas", "Despesas", "Resultado"],
        resumo.Grupos
            .Select(g => Linha(g.Nome, g.ReceitasCentavos, g.DespesasCentavos, g.ResultadoCentavos))
            .Append(Linha("Total", resumo.ReceitasCentavos, resumo.DespesasCentavos, resumo.ResultadoCentavos))
            .ToList());

    private static Tabela Evolucao(ResumoPeriodo resumo) => new(
        "evolucao",
        ["Grupo", .. resumo.Meses.Select(m => Mes(m.Mes)), "Total"],
        resumo.Grupos
            .Select(g => Linha(g.Nome, [.. g.PorMesCentavos, g.ResultadoCentavos]))
            .Append(Linha("Total", [.. resumo.Meses.Select(m => m.ResultadoCentavos), resumo.ResultadoCentavos]))
            .ToList());

    private static Tabela Fluxo(FluxoCaixa fluxo) => new(
        "fluxo-de-caixa",
        ["Mês", "Receitas", "Despesas", "Faturas de cartão", "Transferências", "Saldo final"],
        fluxo.Meses.Select(m => Linha(
            Mes(m.Mes), m.ReceitasCentavos, m.DespesasCentavos, m.FaturasCentavos, m.TransferenciasCentavos, m.SaldoCentavos)).ToList());

    private static Tabela Balanco(Balanco balanco) => new(
        "balanco",
        ["Grupo", "Conta", "Saldo"],
        balanco.Ativos.Select(c => new object?[] { "Ativo", c.Nome, new Dinheiro(c.SaldoCentavos) })
            .Concat(balanco.Passivos.Select(c => new object?[] { "Passivo", c.Nome, new Dinheiro(c.SaldoCentavos) }))
            .Append(["Patrimônio líquido", null, new Dinheiro(balanco.PatrimonioCentavos)])
            .ToList());

    private static Tabela Metas(List<AcompanhamentoMeta> metas) => new(
        "planejado-realizado",
        ["Meta", "Moeda", "Planejado", "Confirmado", "Projetado"],
        metas.ConvertAll(m => new object?[]
        {
            m.Nome, m.Moeda, new Dinheiro(m.PlanejadoCentavos), new Dinheiro(m.ConfirmadoCentavos), new Dinheiro(m.ProjetadoCentavos),
        }));

    private static object?[] Linha(string nome, params long[] valores) => [nome, .. valores.Select(v => (object?)new Dinheiro(v))];

    private async Task<Tabela> ItensAsync(ConsultaRelatorio consulta, CancellationToken cancelamento)
    {
        var itens = await relatorios.LerItensAsync(consulta, MaximoLinhas + 1, cancelamento);
        ExigirTamanho(itens.Count);
        var contas = await nomes.LerAsync(Agrupamento.Conta, cancelamento);
        var categorias = await nomes.LerAsync(Agrupamento.Categoria, cancelamento);
        return new Tabela(
            "itens",
            ["Data", "Descrição", "Conta", "Categoria", "Tipo", "Confirmado", "Valor"],
            itens.ConvertAll(i => new object?[]
            {
                i.Data,
                i.Descricao,
                Nome(contas, i.ContaId),
                Nome(categorias, i.CategoriaId),
                i.Tipo == TipoItem.Receita ? "Receita" : "Despesa",
                i.Confirmado ? "Sim" : "Não",
                new Dinheiro(i.ValorCentavos),
            }));
    }

    private async Task<Tabela> PendenciasAsync(ConsultaRelatorio consulta, CancellationToken cancelamento)
    {
        var linhas = new List<LinhaPendencia>();
        string? cursor = null;
        do
        {
            var pagina = await pendencias.ListarAsync(
                new ConsultaPendencias(consulta.Ate, consulta.Moeda, cursor, LimitePagina), cancelamento);
            linhas.AddRange(pagina.Itens);
            ExigirTamanho(linhas.Count);
            cursor = pagina.Proximo;
        }
        while (cursor is not null);

        var contas = await nomes.LerAsync(Agrupamento.Conta, cancelamento);
        return new Tabela(
            "a-pagar-e-receber",
            ["Vencimento", "Descrição", "Conta", "Situação", "Valor"],
            linhas.ConvertAll(p => new object?[]
            {
                p.Data, p.Descricao, Nome(contas, p.ContaId), p.Vencida ? "Vencida" : "A vencer", new Dinheiro(p.ValorCentavos),
            }));
    }

    private static void ExigirTamanho(int linhas)
    {
        if (linhas > MaximoLinhas)
        {
            throw ErroAplicacao.Invalido("exportacao_grande", $"Escolha um período com até {MaximoLinhas} linhas");
        }
    }
}
