using Dominio.Comum;
using Dominio.Fiscal;
using Dominio.Negocios;

namespace Dominio.Cadastros;

public enum TipoCategoria
{
    Receita,
    Despesa,
}

public sealed class Categoria : Cadastro
{
    public TipoCategoria Tipo { get; set; }

    public Guid? PaiId { get; set; }

    public ClasseCarneLeao? CarneLeao { get; set; }

    public GrupoDre? GrupoDre { get; set; }

    public AtividadeCaixa? Atividade { get; set; }

    public string? CodigoContabil { get; set; }

    public void Classificar(ClasseCarneLeao? classe)
    {
        if (classe is { } escolhida && (escolhida == ClasseCarneLeao.Rendimento) != (Tipo == TipoCategoria.Receita))
        {
            throw ErroAplicacao.Invalido("carne_leao_invalido", "Esta classificação do carnê-leão não combina com o tipo da categoria");
        }

        CarneLeao = classe;
    }

    public static void ExigirSemCiclo(Guid id, Guid? paiId, IReadOnlyDictionary<Guid, Guid?> pais)
    {
        for (var atual = paiId; atual is { } ancestral; atual = pais.GetValueOrDefault(ancestral))
        {
            if (ancestral == id)
            {
                throw ErroAplicacao.Invalido("categoria_em_ciclo", "Uma categoria não pode ficar dentro dela mesma");
            }
        }
    }

    public static HashSet<Guid> ComDescendentes(Guid id, IReadOnlyDictionary<Guid, Guid?> pais)
    {
        var encontradas = new HashSet<Guid> { id };
        var filhas = pais.Where(p => p.Value is not null).ToLookup(p => p.Value!.Value, p => p.Key);
        var pendentes = new Stack<Guid>([id]);
        while (pendentes.TryPop(out var atual))
        {
            foreach (var filha in filhas[atual].Where(encontradas.Add))
            {
                pendentes.Push(filha);
            }
        }

        return encontradas;
    }
}
