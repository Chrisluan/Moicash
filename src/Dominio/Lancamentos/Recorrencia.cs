using Dominio.Comum;

namespace Dominio.Lancamentos;

public enum TipoRecorrencia
{
    Parcelada,
    Fixa,
}

public enum Frequencia
{
    Diaria,
    Semanal,
    Quinzenal,
    Mensal,
    Bimestral,
    Trimestral,
    Semestral,
    Anual,
}

public enum AjusteFimDeSemana
{
    Manter,
    Antecipar,
    Adiar,
}

public enum EscopoSerie
{
    Este,
    EsteEProximos,
    Todos,
}

public sealed class Recorrencia : EntidadeTenant
{
    public const int MinimoParcelas = 2;
    public const int MaximoParcelas = 480;
    public const int MesesAFrente = 24;

    public TipoRecorrencia Tipo { get; set; }

    public Frequencia Frequencia { get; set; }

    public AjusteFimDeSemana FimDeSemana { get; set; }

    public int? Parcelas { get; set; }

    public DateOnly Ancora { get; set; }

    public int AncoraSeq { get; set; } = 1;

    public DateOnly AncoraCompetencia { get; set; }

    public int UltimaSeq { get; set; }

    public DateOnly ProximaData { get; set; }

    public bool Encerrada { get; set; }

    public ModeloLancamento? Modelo { get; set; }

    public static void ValidarParcelas(TipoRecorrencia tipo, int? parcelas)
    {
        var valida = tipo == TipoRecorrencia.Fixa ? parcelas is null : parcelas is >= MinimoParcelas and <= MaximoParcelas;
        if (!valida)
        {
            throw ErroAplicacao.Invalido(
                "parcelas_invalidas",
                $"Informe de {MinimoParcelas} a {MaximoParcelas} parcelas, somente em lançamento parcelado");
        }
    }

    public DateOnly DataDe(int seq) => Calendario.Ajustar(Deslocar(Ancora, seq), FimDeSemana);

    public DateOnly CompetenciaDe(int seq) => Deslocar(AncoraCompetencia, seq);

    public void Reancorar(int seq, DateOnly data, DateOnly competencia)
    {
        Ancora = data;
        AncoraCompetencia = competencia;
        AncoraSeq = seq;
        AtualizarProxima();
    }

    public IEnumerable<int> Avancar(DateOnly hoje)
    {
        var limite = hoje.AddMonths(MesesAFrente);
        AtualizarProxima();
        while (!Encerrada && (Tipo == TipoRecorrencia.Parcelada ? UltimaSeq < Parcelas : UltimaSeq == 0 || ProximaData <= limite))
        {
            UltimaSeq++;
            AtualizarProxima();
            yield return UltimaSeq;
        }
    }

    private void AtualizarProxima() => ProximaData = Deslocar(Ancora, UltimaSeq + 1);

    private DateOnly Deslocar(DateOnly data, int seq) => Calendario.Deslocar(data, Frequencia, seq - AncoraSeq);
}
