using Api.Features.Relatorios;
using Api.Infra;
using Api.Infra.Planilhas;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Lancamentos;
using Dominio.Negocios;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Negocio;

public sealed record CategoriaClassificada(
    Guid Id,
    string Nome,
    TipoCategoria Tipo,
    Guid? PaiId,
    GrupoDre? GrupoDre,
    AtividadeCaixa? Atividade,
    string? CodigoContabil);

public sealed record ContaClassificada(Guid Id, string Nome, TipoConta Tipo, string? CodigoContabil);

public sealed record Classificacao(IReadOnlyList<CategoriaClassificada> Categorias, IReadOnlyList<ContaClassificada> Contas);

public sealed record DadosClassificacaoCategoria(GrupoDre? GrupoDre = null, AtividadeCaixa? Atividade = null, string? CodigoContabil = null);

public sealed record DadosClassificacaoConta(string? CodigoContabil = null);

public sealed class ServicoContabil(FinancasContexto contexto, SessaoAtual sessao)
{
    private const int MaximoLinhas = 20_000;

    public async Task<Classificacao> ListarAsync(CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        var legiveis = sessao.ContasLegiveis();
        return new Classificacao(
            await contexto.Categorias.AsNoTracking().OrderBy(c => c.Tipo).ThenBy(c => c.Nome)
                .Select(c => new CategoriaClassificada(c.Id, c.Nome, c.Tipo, c.PaiId, c.GrupoDre, c.Atividade, c.CodigoContabil))
                .ToListAsync(cancelamento),
            await contexto.Contas.AsNoTracking()
                .Where(c => c.Moeda == Conta.MoedaPadrao && (legiveis == null || legiveis.Contains(c.Id)))
                .OrderBy(c => c.Nome)
                .Select(c => new ContaClassificada(c.Id, c.Nome, c.Tipo, c.CodigoContabil))
                .ToListAsync(cancelamento));
    }

    public Task<int> ClassificarAsync(Guid id, DadosClassificacaoCategoria dados, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Cadastros, NivelAcesso.Escrita);
        return contexto.ComTravaAsync(
            sessao.Membro.TenantId,
            async () =>
            {
                var categoria = await contexto.Categorias.SingleOrDefaultAsync(c => c.Id == id, cancelamento) ?? throw ErroAplicacao.NaoEncontrado();
                CalculoDre.ExigirCombinar(dados.GrupoDre, categoria.Tipo);
                (categoria.GrupoDre, categoria.Atividade) = (dados.GrupoDre, dados.Atividade);
                categoria.CodigoContabil = Codigo(dados.CodigoContabil);
                return await contexto.SaveChangesAsync(cancelamento);
            },
            cancelamento);
    }

    public Task<int> ClassificarContaAsync(Guid id, DadosClassificacaoConta dados, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Cadastros, NivelAcesso.Escrita);
        return contexto.ComTravaAsync(
            sessao.Membro.TenantId,
            async () =>
            {
                var conta = await contexto.Contas.SingleOrDefaultAsync(c => c.Id == id, cancelamento);
                if (conta is null || !sessao.PodeLerConta(id))
                {
                    throw ErroAplicacao.NaoEncontrado();
                }

                conta.CodigoContabil = Codigo(dados.CodigoContabil);
                return await contexto.SaveChangesAsync(cancelamento);
            },
            cancelamento);
    }

    public async Task<Tabela> ExportarAsync(DateOnly de, DateOnly ate, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Relatorios, NivelAcesso.Leitura);
        var periodo = Periodo.Validar(de, ate);
        var legiveis = sessao.ContasLegiveis();
        var movimentos = await (
            from i in contexto.LancamentoItens
            join l in contexto.Lancamentos on i.LancamentoId equals l.Id
            join c in contexto.Contas on l.ContaId equals c.Id
            where l.ConfirmadoEm != null && l.Data >= periodo.De && l.Data <= periodo.Ate && c.Moeda == Conta.MoedaPadrao
                && i.ValorCentavos != 0 && (legiveis == null || legiveis.Contains(c.Id))
            orderby l.Data, l.Id, i.Posicao
            select new { l.Data, l.Descricao, l.ContaId, i.CategoriaId, i.ContaDestinoId, i.ValorCentavos })
            .Take(MaximoLinhas + 1)
            .ToListAsync(cancelamento);
        if (movimentos.Count > MaximoLinhas)
        {
            throw ErroAplicacao.Invalido("exportacao_grande", $"Escolha um período com até {MaximoLinhas} lançamentos");
        }

        var contas = await contexto.Contas.AsNoTracking().ToDictionaryAsync(c => c.Id, c => (c.Nome, c.CodigoContabil), cancelamento);
        var categorias = await contexto.Categorias.AsNoTracking().ToDictionaryAsync(c => c.Id, c => (c.Nome, c.CodigoContabil), cancelamento);
        var faltando = new SortedSet<string>(StringComparer.Ordinal);
        var linhas = movimentos.ConvertAll(m =>
        {
            var conta = CodigoDe(contas, m.ContaId, faltando);
            var outra = m.ContaDestinoId is { } destino
                ? CodigoDe(contas, destino, faltando)
                : CodigoDe(categorias, m.CategoriaId, faltando);
            var (debito, credito) = m.ValorCentavos < 0 ? (outra, conta) : (conta, outra);
            return new object?[] { m.Data, debito, credito, new Dinheiro(Math.Abs(m.ValorCentavos)), m.Descricao };
        });
        return faltando.Count == 0
            ? new Tabela("lancamentos-contabeis", ["Data", "Conta de débito", "Conta de crédito", "Valor", "Histórico"], linhas)
            : throw ErroAplicacao.Conflito(
                "conta_contabil_faltando",
                $"Informe a conta contábil de: {string.Join(", ", faltando.Take(5))}{(faltando.Count > 5 ? $" e mais {faltando.Count - 5}" : string.Empty)}");
    }

    private static string? Codigo(string? texto) => Contato.Opcional(texto, Conta.TamanhoCodigoContabil);

    private static string? CodigoDe(Dictionary<Guid, (string Nome, string? Codigo)> cadastros, Guid? id, SortedSet<string> faltando)
    {
        if (id is not { } chave)
        {
            faltando.Add("lançamentos sem categoria");
            return null;
        }

        var (nome, codigo) = cadastros.GetValueOrDefault(chave, ("cadastro excluído", null));
        if (codigo is null)
        {
            faltando.Add(nome);
        }

        return codigo;
    }
}
