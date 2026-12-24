using System.ComponentModel.DataAnnotations;
using Api.Features.Relatorios;
using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Investimentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Investimentos;

public sealed record ItemCarteira(
    Guid AtivoId,
    string Nome,
    string? Codigo,
    ClasseAtivo Classe,
    string Moeda,
    string Quantidade,
    string PrecoMedio,
    string? Cotacao,
    DateOnly? CotacaoData,
    long CustoCentavos,
    long ValorCentavos,
    long ResultadoCentavos,
    long RealizadoCentavos,
    long ProventosCentavos);

public sealed record FatiaCarteira(ClasseAtivo Classe, long ValorCentavos, int Percentual, int Alvo, long AjusteCentavos);

public sealed record Carteira(
    long CustoCentavos,
    long ValorCentavos,
    long ResultadoCentavos,
    long RealizadoCentavos,
    long ProventosCentavos,
    IReadOnlyList<ItemCarteira> Itens,
    IReadOnlyList<FatiaCarteira> Alocacao);

public sealed record DadosCotacao(Guid AtivoId, DateOnly Data, string Valor);

public sealed record DadosCotacoes([property: Required, MinLength(1), MaxLength(500)] IReadOnlyList<DadosCotacao> Cotacoes);

public sealed record DadosAlvo(ClasseAtivo Classe, int Percentual);

public sealed record DadosAlvos([property: Required, MaxLength(12)] IReadOnlyList<DadosAlvo> Alvos);

public sealed record MesDesempenho(DateOnly Mes, long ValorCentavos, long AplicadoCentavos, int Retorno, int Acumulado, int? Cdi, int? Ipca);

public sealed record DesempenhoCarteira(
    int Retorno,
    int? TaxaInterna,
    int? Volatilidade,
    int? Sharpe,
    int? Cdi,
    int? Ipca,
    IReadOnlyList<MesDesempenho> Meses);

public sealed class ServicoCarteira(FinancasContexto contexto, SessaoAtual sessao, CalendarioTenant calendario)
{
    private const int CemPorCento = 10_000;
    private const int CentavosPorUnidade = 100;

    public async Task<Carteira> ObterAsync(CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Investimentos, NivelAcesso.Leitura);
        var hoje = await calendario.HojeAsync(cancelamento);
        var dados = await CarregarAsync(cancelamento);
        var itens = dados.Ativos.ConvertAll(a => Resumir(a, dados, hoje)).Where(i => i is not null).Select(i => i!).ToList();
        var alvos = await contexto.AlvosAlocacao.ToDictionaryAsync(a => a.Classe, a => a.Percentual, cancelamento);
        var total = itens.Sum(i => i.ValorCentavos);
        var classes = itens.GroupBy(i => i.Classe).ToDictionary(g => g.Key, g => g.Sum(i => i.ValorCentavos));
        return new Carteira(
            itens.Sum(i => i.CustoCentavos),
            total,
            itens.Sum(i => i.ResultadoCentavos),
            itens.Sum(i => i.RealizadoCentavos),
            itens.Sum(i => i.ProventosCentavos),
            itens.OrderByDescending(i => i.ValorCentavos).ThenBy(i => i.Nome, StringComparer.Ordinal).ToList(),
            classes.Keys.Union(alvos.Where(a => a.Value > 0).Select(a => a.Key))
                .Select(c => Fatiar(c, classes.GetValueOrDefault(c), alvos.GetValueOrDefault(c), total, alvos.Values.Sum() > 0))
                .OrderByDescending(f => f.ValorCentavos)
                .ToList());
    }

    public async Task<DesempenhoCarteira> DesempenhoAsync(DateOnly de, DateOnly ate, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Investimentos, NivelAcesso.Leitura);
        var periodo = Periodo.Meses(de, ate);
        var hoje = await calendario.HojeAsync(cancelamento);
        var dados = await CarregarAsync(cancelamento);
        var meses = periodo.PorMes().Where(m => m <= hoje).ToList();
        var fim = Menor(meses.Count == 0 ? de : UltimoDia(meses[^1]), hoje);
        var aportes = dados.Operacoes.SelectMany(o => o)
            .Where(o => o.Data >= periodo.De && o.Data <= fim)
            .Select(o => new FluxoInvestimento(o.Data, Aplicado(o)))
            .Where(f => f.Centavos != 0)
            .ToList();
        var inicial = ValorEm(dados, periodo.De.AddDays(-1));
        var porMes = Desempenho.PorMes(inicial, meses.ConvertAll(m => (m, ValorEm(dados, Menor(UltimoDia(m), hoje)))), aportes);
        while (porMes.Count > 0 && porMes[0] is { ValorCentavos: 0, AplicadoCentavos: 0 })
        {
            porMes.RemoveAt(0);
        }

        var primeiro = porMes.Count == 0 ? periodo.De : porMes[0].Mes;
        var indices = (await contexto.IndicesMensais.Where(i => i.Mes >= primeiro && i.Mes <= fim).ToListAsync(cancelamento))
            .ToDictionary(i => (i.Codigo, i.Mes), i => (double)i.Percentual / 100);
        var cdi = Acumular(porMes, indices, RotinaIndices.Cdi);
        var ipca = Acumular(porMes, indices, RotinaIndices.Ipca);
        var completos = porMes.Where(m => UltimoDia(m.Mes) <= hoje).ToList();
        var livre = completos
            .Where(m => indices.ContainsKey((RotinaIndices.Cdi, m.Mes)))
            .Select(m => indices[(RotinaIndices.Cdi, m.Mes)])
            .ToList();
        var retornos = completos.ConvertAll(m => m.Retorno);
        List<FluxoInvestimento> fluxos =
        [
            new(periodo.De.AddDays(-1), -inicial),
            .. aportes.Select(a => a with { Centavos = -a.Centavos }),
            new(fim, porMes.Count == 0 ? 0 : porMes[^1].ValorCentavos),
        ];
        return new DesempenhoCarteira(
            EmCentesimos(porMes.Count == 0 ? 0 : porMes[^1].Acumulado)!.Value,
            EmCentesimos(Desempenho.TaxaInterna(fluxos.Where(f => f.Centavos != 0).ToList())),
            EmCentesimos(Desempenho.Volatilidade(retornos)),
            Desempenho.Sharpe(retornos, livre) is { } sharpe ? (int)Math.Round(sharpe * 100) : null,
            cdi.FindLast(i => i is not null),
            ipca.FindLast(i => i is not null),
            porMes.Select((m, i) => new MesDesempenho(
                m.Mes, m.ValorCentavos, m.AplicadoCentavos, EmCentesimos(m.Retorno)!.Value, EmCentesimos(m.Acumulado)!.Value, cdi[i], ipca[i])).ToList());
    }

    public Task<int> CotarAsync(DadosCotacoes dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var ids = dados.Cotacoes.Select(c => c.AtivoId).ToHashSet();
            var datas = dados.Cotacoes.Select(c => c.Data).ToHashSet();
            if (await contexto.Ativos.CountAsync(a => ids.Contains(a.Id), cancelamento) != ids.Count)
            {
                throw ErroAplicacao.Invalido("referencia_invalida", "Escolha um investimento deste espaço");
            }

            var atuais = await contexto.Cotacoes
                .Where(c => ids.Contains(c.AtivoId) && datas.Contains(c.Data))
                .ToDictionaryAsync(c => (c.AtivoId, c.Data), cancelamento);
            foreach (var (ativoId, data, valor) in dados.Cotacoes)
            {
                if (!atuais.TryGetValue((ativoId, data), out var cotacao))
                {
                    cotacao = new Cotacao { TenantId = sessao.Membro.TenantId, Id = Guid.CreateVersion7(), AtivoId = ativoId, Data = data };
                    atuais.Add((ativoId, data), contexto.Cotacoes.Add(cotacao).Entity);
                }

                cotacao.Valor = Numero.Ler(valor);
            }

            return await contexto.SaveChangesAsync(cancelamento);
        },
        cancelamento);

    public Task<int> DefinirAlvosAsync(DadosAlvos dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var novos = dados.Alvos.ToLookup(a => a.Classe, a => a.Percentual);
            if (novos.Any(n => n.Count() > 1) || dados.Alvos.Any(a => a.Percentual < 0) || dados.Alvos.Sum(a => (long)a.Percentual) is not (0 or CemPorCento))
            {
                throw ErroAplicacao.Invalido("alvo_invalido", "Os percentuais precisam somar 100%");
            }

            var atuais = await contexto.AlvosAlocacao.ToDictionaryAsync(a => a.Classe, cancelamento);
            foreach (var classe in atuais.Keys.Union(novos.Select(n => n.Key)).ToList())
            {
                var alvo = atuais.GetValueOrDefault(classe)
                    ?? contexto.AlvosAlocacao.Add(new AlvoAlocacao { TenantId = sessao.Membro.TenantId, Id = Guid.CreateVersion7(), Classe = classe }).Entity;
                alvo.Percentual = novos[classe].SingleOrDefault();
            }

            return await contexto.SaveChangesAsync(cancelamento);
        },
        cancelamento);

    private static FatiaCarteira Fatiar(ClasseAtivo classe, long valor, int alvo, long total, bool temAlvo) => new(
        classe,
        valor,
        total <= 0 ? 0 : (int)Math.Round(valor * (decimal)CemPorCento / total),
        alvo,
        temAlvo ? (long)Math.Round((decimal)total * alvo / CemPorCento) - valor : 0);

    private static int? EmCentesimos(double? valor) =>
        valor is { } numero && double.IsFinite(numero) ? (int)Math.Clamp(Math.Round(numero * CemPorCento), int.MinValue, int.MaxValue) : null;

    private static List<int?> Acumular(List<MesCarteira> meses, Dictionary<(string Codigo, DateOnly Mes), double> indices, string codigo)
    {
        double? acumulado = 1;
        return meses.ConvertAll(m =>
        {
            acumulado = indices.TryGetValue((codigo, m.Mes), out var indice) ? acumulado * (1 + indice) : null;
            return EmCentesimos(acumulado - 1);
        });
    }

    private static DateOnly UltimoDia(DateOnly mes) => mes.AddMonths(1).AddDays(-1);

    private static DateOnly Menor(DateOnly a, DateOnly b) => a < b ? a : b;

    private static long EmReais(long centavos, Operacao operacao) => Numero.Centavos(centavos * operacao.Cambio);

    private static long Aplicado(Operacao operacao) => operacao.Tipo switch
    {
        TipoOperacao.Compra => EmReais(operacao.ValorCentavos + operacao.CustosCentavos, operacao),
        TipoOperacao.Venda => -EmReais(operacao.ValorCentavos - operacao.CustosCentavos - operacao.ImpostoRetidoCentavos, operacao),
        _ when operacao.Provento => -EmReais(operacao.ValorCentavos - operacao.CustosCentavos - operacao.ImpostoRetidoCentavos, operacao),
        _ => 0,
    };

    private static ItemCarteira? Resumir(Ativo ativo, DadosCarteira dados, DateOnly hoje)
    {
        var operacoes = dados.Operacoes[ativo.Id].Where(o => o.Data <= hoje).ToList();
        if (operacoes.Count == 0)
        {
            return null;
        }

        var posicao = Posicao.Calcular(ativo, operacoes);
        var cotacao = dados.CotacaoEm(ativo.Id, hoje);
        var custo = Numero.Centavos(posicao.Custo.Reais);
        var valor = Avaliar(ativo, posicao, dados, hoje);
        return new ItemCarteira(
            ativo.Id,
            ativo.Nome,
            ativo.Codigo,
            ativo.Classe,
            ativo.Moeda,
            Numero.Texto(posicao.Quantidade),
            Numero.Texto(posicao.Quantidade == 0 ? 0 : Numero.Limitar(posicao.Custo.Original / posicao.Quantidade / CentavosPorUnidade)),
            cotacao is null ? null : Numero.Texto(cotacao.Valor),
            cotacao?.Data,
            custo,
            valor,
            valor - custo,
            posicao.Resultados.Sum(r => r.ResultadoCentavos),
            operacoes.Where(o => o.Provento).Sum(o => EmReais(o.ValorCentavos - o.CustosCentavos - o.ImpostoRetidoCentavos, o)));
    }

    private static long Avaliar(Ativo ativo, Posicao posicao, DadosCarteira dados, DateOnly data)
    {
        if (posicao.Quantidade == 0 || dados.CotacaoEm(ativo.Id, data) is not { } cotacao)
        {
            return Numero.Centavos(posicao.Custo.Reais);
        }

        return Numero.Centavos(posicao.Quantidade * cotacao.Valor * CentavosPorUnidade * dados.CambioEm(ativo, data));
    }

    private static long ValorEm(DadosCarteira dados, DateOnly data) =>
        dados.Ativos.Sum(a => Avaliar(a, Posicao.Calcular(a, dados.Operacoes[a.Id], data), dados, data));

    private async Task<DadosCarteira> CarregarAsync(CancellationToken cancelamento)
    {
        var ativos = await contexto.Ativos.AsNoTracking().ToListAsync(cancelamento);
        var operacoes = await contexto.Operacoes.AsNoTracking().ToListAsync(cancelamento);
        var cotacoes = await contexto.Cotacoes.AsNoTracking().OrderByDescending(c => c.Data).ToListAsync(cancelamento);
        var cambios = await contexto.Cambios.AsNoTracking().OrderByDescending(c => c.Data).ToListAsync(cancelamento);
        return new DadosCarteira(
            ativos,
            operacoes.ToLookup(o => o.AtivoId),
            cotacoes.ToLookup(c => c.AtivoId),
            cambios.ToLookup(c => c.Moeda, c => (c.Data, c.Valor)));
    }

    private Task<int> GravarAsync(Func<Task<int>> acao, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Investimentos, NivelAcesso.Escrita);
        return contexto.ComTravaAsync(sessao.Membro.TenantId, acao, cancelamento);
    }

    private sealed record DadosCarteira(
        List<Ativo> Ativos,
        ILookup<Guid, Operacao> Operacoes,
        ILookup<Guid, Cotacao> Cotacoes,
        ILookup<string, (DateOnly Data, decimal Valor)> Cambios)
    {
        public Cotacao? CotacaoEm(Guid ativoId, DateOnly data) => Cotacoes[ativoId].FirstOrDefault(c => c.Data <= data);

        public decimal CambioEm(Ativo ativo, DateOnly data)
        {
            if (ativo.Moeda == Conta.MoedaPadrao)
            {
                return 1m;
            }

            var vigente = Cambios[ativo.Moeda].FirstOrDefault(c => c.Data <= data);
            var ultima = Operacoes[ativo.Id].Where(o => o.Data <= data).MaxBy(o => o.Data);
            return vigente.Valor > 0 && (ultima is null || vigente.Data >= ultima.Data) ? vigente.Valor : ultima?.Cambio ?? 0m;
        }
    }
}
