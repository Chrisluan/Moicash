using Dominio.Anexos;
using Dominio.Cartoes;
using Dominio.Comum;

namespace Dominio.Lancamentos;

public enum StatusLancamento
{
    Agendado,
    Pendente,
    Confirmado,
    Conciliado,
}

public sealed class Lancamento : EntidadeTenant
{
    public Guid ContaId { get; set; }

    public long ValorCentavos { get; set; }

    public DateOnly DataPrevista { get; set; }

    public DateOnly? DataEfetiva { get; set; }

    public DateOnly DataCompetencia { get; set; }

    [NaoAuditar]
    public DateOnly Data
    {
        get => DataEfetiva ?? DataPrevista;
        private set => _ = value;
    }

    public int Ordem { get; set; }

    public string Descricao { get; set; } = string.Empty;

    public Guid? ContatoId { get; set; }

    public FormaPagamento? FormaPagamento { get; set; }

    public string? Observacao { get; set; }

    public DateTime? ConfirmadoEm { get; set; }

    public DateTime? ConciliadoEm { get; set; }

    public Guid? EstornoDeId { get; set; }

    public bool Estornado { get; set; }

    public Guid? FaturaId { get; set; }

    public bool FaturaManual { get; set; }

    public Fatura? Fatura { get; set; }

    public Guid? RecorrenciaId { get; set; }

    public int? Seq { get; set; }

    public Recorrencia? Recorrencia { get; set; }

    public List<LancamentoItem> Itens { get; } = [];

    public List<LancamentoTag> Tags { get; } = [];

    public List<Anexo> Anexos { get; } = [];

    public IEnumerable<LancamentoItem> ItensAtivos => Itens.Where(i => i.ExcluidoEm is null).OrderBy(i => i.Posicao);

    public bool PossuiConciliacao => ConciliadoEm is not null || ItensAtivos.Any(i => i.ConciliadoDestinoEm is not null);

    public StatusLancamento Status(DateOnly hoje) => this switch
    {
        { ConciliadoEm: not null } => StatusLancamento.Conciliado,
        { ConfirmadoEm: not null } => StatusLancamento.Confirmado,
        _ => DataPrevista < hoje ? StatusLancamento.Pendente : StatusLancamento.Agendado,
    };

    public void DefinirFatura(Fatura? fatura, bool manual)
    {
        Fatura = fatura;
        FaturaId = fatura?.Id;
        FaturaManual = manual;
    }

    public ModeloLancamento ComoModelo() => new(
        ContaId,
        Descricao,
        ItensAtivos.Select(i => i.ComoModelo()).ToList(),
        ContatoId,
        FormaPagamento,
        Observacao,
        Tags.Select(t => t.TagId).ToList());

    public void Aplicar(ModeloLancamento modelo, DateTime agora)
    {
        ContaId = modelo.ContaId;
        Descricao = modelo.Descricao;
        ContatoId = modelo.ContatoId;
        FormaPagamento = modelo.FormaPagamento;
        Observacao = modelo.Observacao;
        AplicarItens(modelo.Itens, agora);
        ValorCentavos = modelo.Itens.Sum(i => i.ValorCentavos);
    }

    public void Datar(DateOnly prevista, DateOnly competencia)
    {
        DataPrevista = prevista;
        DataCompetencia = competencia;
    }

    public void Efetivar(DateOnly? data, DateOnly hoje, DateTime agora)
    {
        if (data > hoje)
        {
            throw ErroAplicacao.Invalido("data_futura", "A data de confirmação não pode ser futura");
        }

        DataEfetiva = data;
        ConfirmadoEm = data is null ? null : ConfirmadoEm ?? agora;
    }

    public void Conciliar(Guid contaId, DateTime? quando)
    {
        if (quando is not null && ConfirmadoEm is null)
        {
            throw ErroAplicacao.Conflito("nao_confirmado", "Confirme o lançamento antes de conciliar");
        }

        var destinos = ItensAtivos.Where(i => i.ContaDestinoId == contaId).ToList();
        if (contaId != ContaId && destinos.Count == 0)
        {
            throw ErroAplicacao.Invalido("conta_fora_do_lancamento", "Esta conta não faz parte do lançamento");
        }

        if (contaId == ContaId)
        {
            ConciliadoEm = quando;
        }

        destinos.ForEach(i => i.ConciliadoDestinoEm = quando);
    }

    public Lancamento Estornar(Guid id, DateOnly data, DateOnly hoje, DateTime agora)
    {
        if (ConfirmadoEm is null)
        {
            throw ErroAplicacao.Conflito("nao_confirmado", "Só é possível estornar um lançamento confirmado");
        }

        ExigirSemVinculoDeEstorno();
        var modelo = ComoModelo();
        var estorno = new Lancamento { TenantId = TenantId, Id = id, EstornoDeId = Id };
        estorno.Datar(data, data);
        estorno.Efetivar(data, hoje, agora);
        estorno.Aplicar(
            modelo with
            {
                Itens = modelo.Itens.Select(i => i with
                {
                    ValorCentavos = -i.ValorCentavos,
                    ValorDestinoCentavos = -i.ValorDestinoCentavos,
                }).ToList(),
            },
            agora);
        Estornado = true;
        return estorno;
    }

    public void Excluir(DateTime agora)
    {
        ExigirSemConciliacao();
        if (Estornado)
        {
            throw ErroAplicacao.Conflito("possui_estorno", "Exclua o estorno antes de alterar este lançamento");
        }

        foreach (var item in ItensAtivos.ToList())
        {
            item.ExcluidoEm = agora;
        }

        ExcluidoEm = agora;
    }

    public void ExigirEditavel()
    {
        ExigirSemConciliacao();
        ExigirSemVinculoDeEstorno();
    }

    private void ExigirSemConciliacao()
    {
        if (PossuiConciliacao)
        {
            throw ErroAplicacao.Conflito("conciliado", "Desfaça a conciliação antes de alterar este lançamento");
        }
    }

    private void ExigirSemVinculoDeEstorno()
    {
        if (Estornado)
        {
            throw ErroAplicacao.Conflito("possui_estorno", "Exclua o estorno antes de alterar este lançamento");
        }

        if (EstornoDeId is not null)
        {
            throw ErroAplicacao.Conflito("estorno_nao_editavel", "Um estorno só pode ser excluído");
        }
    }

    private void AplicarItens(IReadOnlyList<ModeloItem> modelos, DateTime agora)
    {
        var atuais = ItensAtivos.ToList();
        for (var i = 0; i < modelos.Count; i++)
        {
            if (i >= atuais.Count)
            {
                Itens.Add(new LancamentoItem { TenantId = TenantId, Id = Guid.CreateVersion7(), LancamentoId = Id, Posicao = i });
                atuais.Add(Itens[^1]);
            }

            atuais[i].Posicao = i;
            atuais[i].Aplicar(modelos[i]);
        }

        foreach (var sobra in atuais.Skip(modelos.Count))
        {
            sobra.ExcluidoEm = agora;
        }
    }
}
