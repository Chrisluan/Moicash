using Api.Features.Relatorios;
using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Fiscal;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Fiscal;

public sealed record DadosCarneLeao(int Dependentes);

public sealed record ApuracaoCarneLeao(int Ano, int Dependentes, string CodigoReceita, bool SemCategorias, IReadOnlyList<MesCarneLeao> Meses);

public sealed class ServicoCarneLeao(FinancasContexto contexto, SessaoAtual sessao, RegistrosFinanceiros registros)
{
    private const int PrimeiroAno = 2000;
    private const int UltimoAno = 2100;

    public async Task<ApuracaoCarneLeao> ApurarAsync(int ano, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        ExigirAno(ano);
        var classes = await contexto.Categorias.AsNoTracking()
            .Where(c => c.CarneLeao != null)
            .ToDictionaryAsync(c => c.Id, c => c.CarneLeao!.Value, cancelamento);
        var filtro = new FiltroRegistros(new Periodo(new DateOnly(ano, 1, 1), new DateOnly(ano, 12, 31)), Regime.Caixa, Conta.MoedaPadrao, true);
        var somas = classes.Count == 0 ? [] : await registros.SomarPorMesAsync(filtro, Agrupamento.Categoria, cancelamento);
        var movimentos = somas
            .Where(s => s.Chave is { } id && classes.ContainsKey(id))
            .GroupBy(s => s.PrimeiroDia)
            .Select(mes => new MovimentoCarneLeao(
                mes.Key,
                mes.Where(s => classes[s.Chave!.Value] == ClasseCarneLeao.Rendimento).Sum(s => s.Receitas),
                Despesas(mes, classes, ClasseCarneLeao.LivroCaixa),
                Despesas(mes, classes, ClasseCarneLeao.Previdencia),
                Despesas(mes, classes, ClasseCarneLeao.Pensao)))
            .ToList();
        var dependentes = await contexto.AnosCarneLeao.Where(a => a.Ano == ano).Select(a => a.Dependentes).SingleOrDefaultAsync(cancelamento);
        return new ApuracaoCarneLeao(ano, dependentes, CarneLeao.CodigoReceita, classes.Count == 0, CarneLeao.Apurar(ano, dependentes, movimentos));
    }

    public Task<ApuracaoCarneLeao> DefinirAsync(int ano, DadosCarneLeao dados, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Escrita);
        ExigirAno(ano);
        var tenantId = sessao.Membro.TenantId;
        return contexto.ComTravaAsync(
            tenantId,
            async () =>
            {
                var registro = await contexto.AnosCarneLeao.SingleOrDefaultAsync(a => a.Ano == ano, cancelamento)
                    ?? contexto.AnosCarneLeao.Add(new AnoCarneLeao { TenantId = tenantId, Id = Guid.CreateVersion7(), Ano = ano }).Entity;
                registro.Definir(dados.Dependentes);
                await contexto.SaveChangesAsync(cancelamento);
                return await ApurarAsync(ano, cancelamento);
            },
            cancelamento);
    }

    private static long Despesas(IEnumerable<SomaMensal> mes, Dictionary<Guid, ClasseCarneLeao> classes, ClasseCarneLeao classe) =>
        Math.Max(0, -mes.Where(s => classes[s.Chave!.Value] == classe).Sum(s => s.Despesas));

    private static void ExigirAno(int ano)
    {
        if (ano is < PrimeiroAno or > UltimoAno)
        {
            throw ErroAplicacao.Invalido("ano_invalido", "Informe um ano válido");
        }
    }
}

public static class Endpoints
{
    public static void MapearFiscal(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/carne-leao").WithTags("Fiscal");
        grupo.MapGet("/{ano:int}", async (int ano, ServicoCarneLeao servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.ApurarAsync(ano, cancelamento)));
        grupo.MapPut("/{ano:int}", async (int ano, DadosCarneLeao dados, ServicoCarneLeao servico, CancellationToken cancelamento) =>
            TypedResults.Ok(await servico.DefinirAsync(ano, dados, cancelamento)));
    }
}
