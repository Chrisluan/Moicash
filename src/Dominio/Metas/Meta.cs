using Dominio.Cadastros;
using Dominio.Comum;

namespace Dominio.Metas;

public enum TipoMeta
{
    Categoria,
    Centro,
    Projeto,
    Economia,
    Investimento,
}

public sealed class Meta : Cadastro
{
    public const long ValorMaximo = 10_000_000_000_000;

    public TipoMeta Tipo { get; set; }

    public Guid? CategoriaId { get; set; }

    public Guid? CentroId { get; set; }

    public Guid? ProjetoId { get; set; }

    public string Moeda { get; set; } = Conta.MoedaPadrao;

    public long ValorCentavos { get; set; }

    public DateOnly Inicio { get; set; }

    public DateOnly? Fim { get; set; }

    public Guid? AlvoId => CategoriaId ?? CentroId ?? ProjetoId;

    public void DefinirAlvo(TipoMeta tipo, Guid? categoriaId, Guid? centroId, Guid? projetoId)
    {
        var coerente = (categoriaId is not null) == (tipo == TipoMeta.Categoria)
            && (centroId is not null) == (tipo == TipoMeta.Centro)
            && (projetoId is not null) == (tipo == TipoMeta.Projeto);
        if (!coerente)
        {
            throw ErroAplicacao.Invalido("alvo_invalido", "Escolha o cadastro que corresponde ao tipo da meta");
        }

        (Tipo, CategoriaId, CentroId, ProjetoId) = (tipo, categoriaId, centroId, projetoId);
    }

    public void DefinirValor(long valorCentavos, DateOnly inicio, DateOnly? fim)
    {
        if (valorCentavos is <= 0 or > ValorMaximo)
        {
            throw ErroAplicacao.Invalido("valor_invalido", "Informe um valor maior que zero");
        }

        if (fim < inicio)
        {
            throw ErroAplicacao.Invalido("periodo_invalido", "O fim deve ser depois do início");
        }

        ValorCentavos = valorCentavos;
        Inicio = PrimeiroDia(inicio);
        Fim = fim is { } data ? PrimeiroDia(data) : null;
    }

    public bool Sobrepoe(Meta outra) =>
        !Arquivada
        && !outra.Arquivada
        && Id != outra.Id
        && Tipo == outra.Tipo
        && AlvoId == outra.AlvoId
        && Moeda == outra.Moeda
        && Inicio <= (outra.Fim ?? DateOnly.MaxValue)
        && outra.Inicio <= (Fim ?? DateOnly.MaxValue);

    public bool ValeEm(DateOnly mes) => Inicio <= mes && (Fim is null || mes <= Fim);

    public void Trocar(Guid origem, Guid destino)
    {
        CategoriaId = CategoriaId == origem ? destino : CategoriaId;
        CentroId = CentroId == origem ? destino : CentroId;
        ProjetoId = ProjetoId == origem ? destino : ProjetoId;
    }

    private static DateOnly PrimeiroDia(DateOnly data) => new(data.Year, data.Month, 1);
}
