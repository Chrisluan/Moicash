using Api.Features.Lancamentos;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Relatorios;

public sealed class ServicoRelatorios(
    FinancasContexto contexto,
    SessaoAtual sessao,
    RegistrosFinanceiros registros,
    NomesCadastros nomes,
    ServicoExtrato extrato)
{
    private const string SemGrupo = "Não informado";

    public async Task<ResumoPeriodo> ResumirAsync(ConsultaRelatorio consulta, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        var filtro = consulta.ComoFiltro();
        var totais = await registros.SomarPorMesAsync(filtro, null, cancelamento);
        var grupos = await registros.SomarPorMesAsync(filtro, consulta.Agrupamento, cancelamento);
        var porId = await nomes.LerAsync(consulta.Agrupamento, cancelamento);
        var meses = filtro.Periodo.PorMes();
        return new ResumoPeriodo(
            filtro.Moeda,
            totais.Sum(t => t.Receitas),
            totais.Sum(t => t.Despesas),
            totais.Sum(t => t.Receitas + t.Despesas),
            meses.ConvertAll(m => ResumirMes(m, totais)),
            grupos.GroupBy(g => g.Chave)
                .Select(g => ResumirGrupo(g.Key, g.ToList(), meses, porId))
                .OrderByDescending(g => Math.Abs(g.ResultadoCentavos))
                .ThenBy(g => g.Nome, StringComparer.Ordinal)
                .ToList());
    }

    public async Task<PaginaItens> ListarItensAsync(
        ConsultaRelatorio consulta,
        ConsultaItens pagina,
        CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        var filtrados = Filtrar(consulta, pagina);
        if (CursorData.Ler(pagina.Cursor) is { } cursor)
        {
            filtrados = filtrados.Where(r => r.Data > cursor.Data || (r.Data == cursor.Data && r.ItemId > cursor.Id));
        }

        var itens = await LerAsync(filtrados, pagina.Limite + 1, cancelamento);
        var visiveis = itens.Take(pagina.Limite).ToList();
        return new PaginaItens(
            visiveis, itens.Count > pagina.Limite ? new CursorData(visiveis[^1].Data, 0, visiveis[^1].Id).ToString() : null);
    }

    public Task<List<LinhaItem>> LerItensAsync(ConsultaRelatorio consulta, int limite, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        return LerAsync(Filtrar(consulta, new ConsultaItens(null)), limite, cancelamento);
    }

    public async Task<Balanco> BalancoAsync(DateOnly data, string moeda, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        var valida = Conta.ValidarMoeda(moeda);
        var saldos = (await extrato.CalcularSaldosAsync(data, cancelamento)).Contas.ToDictionary(s => s.ContaId, s => s.ProjetadoCentavos);
        var contas = (await contexto.Contas.AsNoTracking()
                .Where(c => c.Moeda == valida && !c.Arquivada)
                .OrderBy(c => c.Nome)
                .ToListAsync(cancelamento))
            .Where(c => saldos.ContainsKey(c.Id))
            .Select(c => new ContaBalanco(c.Id, c.Nome, c.Tipo, saldos[c.Id]))
            .ToList();
        var ativos = contas.Where(c => c.SaldoCentavos > 0).ToList();
        var passivos = contas.Where(c => c.SaldoCentavos < 0).ToList();
        return new Balanco(
            valida,
            data,
            ativos,
            passivos,
            ativos.Sum(c => c.SaldoCentavos),
            passivos.Sum(c => c.SaldoCentavos),
            contas.Sum(c => c.SaldoCentavos));
    }

    private static MesResumo ResumirMes(DateOnly mes, List<SomaMensal> somas)
    {
        var doMes = somas.Find(s => s.PrimeiroDia == mes) ?? new SomaMensal();
        return new MesResumo(mes, doMes.Receitas, doMes.Despesas, doMes.Receitas + doMes.Despesas);
    }

    private static GrupoResumo ResumirGrupo(
        Guid? id,
        List<SomaMensal> somas,
        List<DateOnly> meses,
        Dictionary<Guid, string> nomes) => new(
        id,
        id is { } chave ? nomes.GetValueOrDefault(chave, SemGrupo) : SemGrupo,
        somas.Sum(s => s.Receitas),
        somas.Sum(s => s.Despesas),
        somas.Sum(s => s.Receitas + s.Despesas),
        meses.ConvertAll(m => somas.Where(s => s.PrimeiroDia == m).Sum(s => s.Receitas + s.Despesas)));

    private static Task<List<LinhaItem>> LerAsync(IQueryable<RegistroFinanceiro> registros, int limite, CancellationToken cancelamento) =>
        registros
            .OrderBy(r => r.Data).ThenBy(r => r.ItemId)
            .Take(limite)
            .Select(r => new LinhaItem(
                r.ItemId, r.LancamentoId, r.Data, r.Descricao, r.ContaId, r.CategoriaId, r.ContatoId, r.Tipo, r.Valor, r.Confirmado))
            .ToListAsync(cancelamento);

    private IQueryable<RegistroFinanceiro> Filtrar(ConsultaRelatorio consulta, ConsultaItens pagina)
    {
        var porGrupo = pagina.SemGrupo || pagina.GrupoId is not null;
        var agrupados = registros.Agrupar(consulta.ComoFiltro(), porGrupo ? consulta.Agrupamento : null);
        return (porGrupo ? agrupados.Where(a => a.Chave == pagina.GrupoId) : agrupados).Select(a => a.Registro);
    }
}
