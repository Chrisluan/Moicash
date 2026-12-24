using Dominio.Cadastros;
using Dominio.Comum;

namespace Dominio.Regras;

public sealed class RegraClassificacao : Cadastro
{
    public Guid? CategoriaId { get; set; }

    public Guid? CentroId { get; set; }

    public Guid? ProjetoId { get; set; }

    public Guid? ContatoId { get; set; }

    public void Definir(Guid? categoriaId, Guid? centroId, Guid? projetoId, Guid? contatoId)
    {
        if (categoriaId is null && centroId is null && projetoId is null && contatoId is null)
        {
            throw ErroAplicacao.Invalido("regra_vazia", "Escolha o que a regra deve preencher");
        }

        (CategoriaId, CentroId, ProjetoId, ContatoId) = (categoriaId, centroId, projetoId, contatoId);
    }

    public void Trocar(Guid origem, Guid destino)
    {
        CategoriaId = CategoriaId == origem ? destino : CategoriaId;
        CentroId = CentroId == origem ? destino : CentroId;
        ProjetoId = ProjetoId == origem ? destino : ProjetoId;
        ContatoId = ContatoId == origem ? destino : ContatoId;
    }
}
