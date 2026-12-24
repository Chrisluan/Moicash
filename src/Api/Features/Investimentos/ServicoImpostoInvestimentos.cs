using Api.Infra.Planilhas;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Dominio.Investimentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Investimentos;

public sealed record BemDeclarado(
    string Nome,
    string? Codigo,
    ClasseAtivo Classe,
    string QuantidadeAnterior,
    long CustoAnteriorCentavos,
    string Quantidade,
    long CustoCentavos);

public sealed record ProventoDeclarado(string Nome, string? Codigo, TipoOperacao Tipo, long ValorCentavos, long ImpostoRetidoCentavos);

public sealed record AnoInvestimentos(
    int Ano,
    string DarfBolsa,
    string DarfCripto,
    IReadOnlyList<MesInvestimentos> Meses,
    ApuracaoExterior Exterior,
    IReadOnlyList<BemDeclarado> Bens,
    IReadOnlyList<ProventoDeclarado> Proventos);

public sealed class ServicoImpostoInvestimentos(FinancasContexto contexto, SessaoAtual sessao)
{
    private const int PrimeiroAno = 2000;
    private const int UltimoAno = 2100;

    public async Task<AnoInvestimentos> ApurarAsync(int ano, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Investimentos, NivelAcesso.Leitura);
        if (ano is < PrimeiroAno or > UltimoAno)
        {
            throw ErroAplicacao.Invalido("ano_invalido", "Informe um ano válido");
        }

        var fim = new DateOnly(ano, 12, 31);
        var ativos = await contexto.Ativos.AsNoTracking().OrderBy(a => a.Classe).ThenBy(a => a.Nome).ToListAsync(cancelamento);
        var operacoes = (await contexto.Operacoes.AsNoTracking().Where(o => o.Data <= fim).ToListAsync(cancelamento)).ToLookup(o => o.AtivoId);
        var posicoes = ativos.ConvertAll(a => (Ativo: a, Atual: Posicao.Calcular(a, operacoes[a.Id]), Anterior: Posicao.Calcular(a, operacoes[a.Id], fim.AddYears(-1))));
        var resultados = posicoes.SelectMany(p => p.Atual.Resultados).ToList();
        var retidos = ativos.Where(a => a.EmBolsa)
            .SelectMany(a => operacoes[a.Id])
            .Where(o => o.Tipo == TipoOperacao.Venda && o.ImpostoRetidoCentavos > 0)
            .Select(o => new ValorNoMes(o.Data, o.ImpostoRetidoCentavos))
            .ToList();
        var rendimentosExterior = ativos.Where(a => a.Classe == ClasseAtivo.Exterior)
            .SelectMany(a => operacoes[a.Id])
            .Where(o => o.Provento)
            .Select(o => new ValorNoMes(o.Data, Numero.Centavos(o.ValorCentavos * o.Cambio)))
            .ToList();
        return new AnoInvestimentos(
            ano,
            RegraInvestimentos.DarfBolsa,
            RegraInvestimentos.DarfGanhoCapital,
            ImpostoInvestimentos.ApurarMeses(ano, resultados, retidos),
            ImpostoInvestimentos.ApurarExterior(ano, resultados, rendimentosExterior),
            posicoes.Where(p => p.Atual.Quantidade != 0 || p.Anterior.Quantidade != 0).Select(p => new BemDeclarado(
                p.Ativo.Nome,
                p.Ativo.Codigo,
                p.Ativo.Classe,
                Numero.Texto(p.Anterior.Quantidade),
                Numero.Centavos(p.Anterior.Custo.Reais),
                Numero.Texto(p.Atual.Quantidade),
                Numero.Centavos(p.Atual.Custo.Reais))).ToList(),
            ativos.SelectMany(a => operacoes[a.Id].Where(o => o.Provento && o.Data.Year == ano).GroupBy(o => o.Tipo).Select(g => new ProventoDeclarado(
                a.Nome,
                a.Codigo,
                g.Key,
                g.Sum(o => Numero.Centavos(o.ValorCentavos * o.Cambio)),
                g.Sum(o => Numero.Centavos(o.ImpostoRetidoCentavos * o.Cambio))))).ToList());
    }

    public async Task<Tabela> ExportarAsync(int ano, CancellationToken cancelamento)
    {
        var apurado = await ApurarAsync(ano, cancelamento);
        var linhas = new List<object?[]>();
        foreach (var mes in apurado.Meses)
        {
            Incluir("Imposto do mês", $"{mes.Mes:MM/yyyy}", "Resultado comum", mes.Comum.ResultadoCentavos);
            Incluir("Imposto do mês", $"{mes.Mes:MM/yyyy}", "Resultado day trade", mes.DayTrade.ResultadoCentavos);
            Incluir("Imposto do mês", $"{mes.Mes:MM/yyyy}", "Resultado FII", mes.Imobiliario.ResultadoCentavos);
            Incluir("Imposto do mês", $"{mes.Mes:MM/yyyy}", "Ganho isento em ações", mes.IsentoAcoesCentavos);
            Incluir("Imposto do mês", $"{mes.Mes:MM/yyyy}", $"DARF {apurado.DarfBolsa}", mes.DarfBolsaCentavos);
            Incluir("Imposto do mês", $"{mes.Mes:MM/yyyy}", $"DARF {apurado.DarfCripto}", mes.DarfCriptoCentavos);
        }

        foreach (var bem in apurado.Bens)
        {
            Incluir("Bens", bem.Codigo ?? bem.Nome, $"Custo em 31/12/{ano - 1} ({bem.QuantidadeAnterior})", bem.CustoAnteriorCentavos);
            Incluir("Bens", bem.Codigo ?? bem.Nome, $"Custo em 31/12/{ano} ({bem.Quantidade})", bem.CustoCentavos);
        }

        foreach (var provento in apurado.Proventos)
        {
            Incluir("Proventos", provento.Codigo ?? provento.Nome, LeitorNota.NomeDe(provento.Tipo), provento.ValorCentavos);
            Incluir("Proventos", provento.Codigo ?? provento.Nome, "Imposto retido", provento.ImpostoRetidoCentavos);
        }

        Incluir("Exterior", $"{ano}", "Base de cálculo", apurado.Exterior.BaseCentavos);
        Incluir("Exterior", $"{ano}", "Imposto", apurado.Exterior.ImpostoCentavos);
        return new Tabela($"investimentos-{ano}", ["Seção", "Item", "Descrição", "Valor"], linhas);

        void Incluir(string secao, string item, string descricao, long valor)
        {
            if (valor != 0)
            {
                linhas.Add([secao, item, descricao, new Dinheiro(valor)]);
            }
        }
    }
}
