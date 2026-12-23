using Dados;
using Dominio.Cadastros;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Relatorios;

public sealed class NomesCadastros(FinancasContexto contexto)
{
    public async Task<Dictionary<Guid, string>> LerAsync(Agrupamento agrupar, CancellationToken cancelamento) => agrupar switch
    {
        Agrupamento.Categoria => await CategoriasAsync(cancelamento),
        Agrupamento.Centro => await LerAsync(contexto.Centros, cancelamento),
        Agrupamento.Projeto => await LerAsync(contexto.Projetos, cancelamento),
        Agrupamento.Contato => await LerAsync(contexto.Contatos, cancelamento),
        Agrupamento.Tag => await LerAsync(contexto.Tags, cancelamento),
        _ => await LerAsync(contexto.Contas, cancelamento),
    };

    private static Task<Dictionary<Guid, string>> LerAsync<T>(IQueryable<T> cadastros, CancellationToken cancelamento)
        where T : Cadastro =>
        cadastros.Select(c => new { c.Id, c.Nome }).ToDictionaryAsync(c => c.Id, c => c.Nome, cancelamento);

    private async Task<Dictionary<Guid, string>> CategoriasAsync(CancellationToken cancelamento)
    {
        var categorias = await contexto.Categorias.AsNoTracking().ToDictionaryAsync(c => c.Id, cancelamento);
        return categorias.ToDictionary(c => c.Key, c => Completo(c.Value));

        string Completo(Categoria categoria) =>
            categoria.PaiId is { } paiId && categorias.TryGetValue(paiId, out var pai)
                ? $"{Completo(pai)} › {categoria.Nome}"
                : categoria.Nome;
    }
}
