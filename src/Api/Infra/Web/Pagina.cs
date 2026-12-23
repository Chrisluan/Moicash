using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Api.Infra.Web;

public sealed record Pagina<T>(IReadOnlyList<T> Itens, Guid? Proximo);

public static class Pagina
{
    public static Pagina<T> Montar<T>(List<T> itens, int limite, Func<T, Guid> id)
    {
        var temMais = itens.Count > limite;
        var visiveis = temMais ? itens[..limite] : itens;
        return new(visiveis, temMais ? id(visiveis[^1]) : null);
    }
}

public sealed record Paginacao(Guid? Cursor, [property: Range(1, 200)][property: DefaultValue(50)] int Limite = 50);
