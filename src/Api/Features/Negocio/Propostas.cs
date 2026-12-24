using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Api.Features.Lancamentos;
using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Lancamentos;
using Dominio.Negocios;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Negocio;

public sealed record DadosProposta(
    string Titulo,
    Guid ContatoId,
    DateOnly Data,
    [property: Required, MinLength(1), MaxLength(100)] IReadOnlyList<ItemProposta> Itens,
    DateOnly? ValidaAte = null,
    long DescontoCentavos = 0,
    string? Observacao = null);

public sealed record DadosSituacaoProposta(SituacaoProposta Situacao);

public sealed record DadosVenda(
    Guid ContaId,
    DateOnly PrimeiroVencimento,
    Guid? CategoriaId = null,
    [property: Range(1, 480)] int Parcelas = 1,
    DateOnly? Data = null);

public sealed record ConsultaPropostas(
    string? Situacao,
    Guid? Cursor,
    [property: Range(1, 200)][property: DefaultValue(50)] int Limite = 50);

public sealed record RecebimentoVenda(int Parcelas, int ParcelasRecebidas, long RecebidoCentavos, DateOnly? ProximoVencimento, bool Atrasado);

public sealed record PropostaResumo(
    Guid Id,
    long Rev,
    int Numero,
    string Titulo,
    Guid ContatoId,
    string Contato,
    DateOnly Data,
    DateOnly? ValidaAte,
    bool Expirada,
    IReadOnlyList<ItemProposta> Itens,
    long DescontoCentavos,
    long TotalCentavos,
    string? Observacao,
    SituacaoProposta Situacao,
    DateOnly? VendidaEm,
    Guid? LancamentoId,
    RecebimentoVenda? Recebimento);

public sealed class ServicoPropostas(
    FinancasContexto contexto,
    SessaoAtual sessao,
    CalendarioTenant calendario,
    ServicoLancamentos lancamentos)
{
    public async Task<Pagina<PropostaResumo>> ListarAsync(ConsultaPropostas consulta, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        var situacao = EnumConsulta.Ler<SituacaoProposta>(consulta.Situacao);
        var propostas = await contexto.Propostas.AsNoTracking()
            .Where(p => situacao == null || p.Situacao == situacao)
            .Where(p => consulta.Cursor == null || p.Id < consulta.Cursor)
            .OrderByDescending(p => p.Id)
            .Take(consulta.Limite + 1)
            .ToListAsync(cancelamento);
        return Pagina.Montar(await ResumirAsync(propostas, cancelamento), consulta.Limite, p => p.Id);
    }

    public async Task<PropostaResumo> ObterAsync(Guid id, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        return (await ResumirAsync([await BuscarAsync(id, cancelamento)], cancelamento))[0];
    }

    public Task<PropostaResumo> CriarAsync(DadosProposta dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var proposta = new Proposta
            {
                TenantId = sessao.Membro.TenantId,
                Id = Guid.CreateVersion7(),
                Numero = 1 + (await contexto.Propostas.IgnoreQueryFilters([Filtros.Excluidos]).MaxAsync(p => (int?)p.Numero, cancelamento) ?? 0),
            };
            await PreencherAsync(proposta, dados, cancelamento);
            contexto.Propostas.Add(proposta);
            return proposta;
        },
        cancelamento);

    public Task<PropostaResumo> AlterarAsync(Guid id, long rev, DadosProposta dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var proposta = await BuscarParaAlterarAsync(id, rev, cancelamento);
            await PreencherAsync(proposta, dados, cancelamento);
            return proposta;
        },
        cancelamento);

    public Task<PropostaResumo> MudarSituacaoAsync(Guid id, long rev, SituacaoProposta situacao, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var proposta = await BuscarParaAlterarAsync(id, rev, cancelamento);
            proposta.Mudar(situacao);
            return proposta;
        },
        cancelamento);

    public Task<PropostaResumo> VenderAsync(Guid id, long rev, DadosVenda dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var proposta = await BuscarParaAlterarAsync(id, rev, cancelamento);
            proposta.ExigirAberta();
            if (!await contexto.Contas.AnyAsync(c => c.Id == dados.ContaId && c.Moeda == Conta.MoedaPadrao, cancelamento))
            {
                throw ErroAplicacao.Invalido("conta_invalida", "Escolha uma conta em reais");
            }

            var data = dados.Data ?? await calendario.HojeAsync(cancelamento);
            var criado = await lancamentos.CriarAsync(
                new DadosLancamento(
                    dados.ContaId,
                    dados.PrimeiroVencimento,
                    proposta.Titulo,
                    [new ModeloItem(TipoItem.Receita, proposta.TotalCentavos, dados.CategoriaId)],
                    DataCompetencia: data,
                    ContatoId: proposta.ContatoId,
                    Recorrencia: dados.Parcelas > 1
                        ? new DadosRecorrencia(TipoRecorrencia.Parcelada, Frequencia.Mensal, dados.Parcelas)
                        : null),
                cancelamento);
            proposta.Vender(criado.Id, data);
            return proposta;
        },
        cancelamento);

    public Task ExcluirAsync(Guid id, long rev, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Escrita);
        return contexto.ComTravaAsync(
            sessao.Membro.TenantId,
            async () =>
            {
                var proposta = await BuscarParaAlterarAsync(id, rev, cancelamento);
                proposta.ExigirAberta();
                contexto.Propostas.Remove(proposta);
                return await contexto.SaveChangesAsync(cancelamento);
            },
            cancelamento);
    }

    private Task<PropostaResumo> GravarAsync(Func<Task<Proposta>> acao, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Escrita);
        return contexto.ComTravaAsync(
            sessao.Membro.TenantId,
            async () =>
            {
                var proposta = await acao();
                await contexto.SaveChangesAsync(cancelamento);
                return (await ResumirAsync([proposta], cancelamento))[0];
            },
            cancelamento);
    }

    private async Task PreencherAsync(Proposta proposta, DadosProposta dados, CancellationToken cancelamento)
    {
        if (!await contexto.Contatos.AnyAsync(c => c.Id == dados.ContatoId, cancelamento))
        {
            throw ErroAplicacao.Invalido("referencia_invalida", "Escolha um contato deste espaço");
        }

        proposta.ContatoId = dados.ContatoId;
        proposta.Definir(dados.Titulo, dados.Data, dados.ValidaAte, dados.Itens, dados.DescontoCentavos, dados.Observacao);
    }

    private async Task<Proposta> BuscarAsync(Guid id, CancellationToken cancelamento) =>
        await contexto.Propostas.SingleOrDefaultAsync(p => p.Id == id, cancelamento) ?? throw ErroAplicacao.NaoEncontrado();

    private async Task<Proposta> BuscarParaAlterarAsync(Guid id, long rev, CancellationToken cancelamento)
    {
        var proposta = await BuscarAsync(id, cancelamento);
        RevEsperada.Conferir(proposta, rev);
        if (proposta.LancamentoId is { } lancamentoId && !(await ParcelasAsync([lancamentoId], cancelamento)).Exists(_ => true))
        {
            proposta.Reabrir();
        }

        return proposta;
    }

    private async Task<List<PropostaResumo>> ResumirAsync(List<Proposta> propostas, CancellationToken cancelamento)
    {
        var hoje = await calendario.HojeAsync(cancelamento);
        var contatoIds = propostas.Select(p => p.ContatoId).ToHashSet();
        var contatos = await contexto.Contatos.Where(c => contatoIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Nome, cancelamento);
        var parcelas = (await ParcelasAsync(propostas.Select(p => p.LancamentoId).OfType<Guid>().ToList(), cancelamento)).ToLookup(p => p.Origem);
        return propostas.ConvertAll(p => new PropostaResumo(
            p.Id,
            p.Rev,
            p.Numero,
            p.Titulo,
            p.ContatoId,
            contatos.GetValueOrDefault(p.ContatoId, string.Empty),
            p.Data,
            p.ValidaAte,
            p.Situacao is SituacaoProposta.Rascunho or SituacaoProposta.Enviada && p.ValidaAte < hoje,
            p.Itens,
            p.DescontoCentavos,
            p.TotalCentavos,
            p.Observacao,
            p.Situacao,
            p.VendidaEm,
            p.LancamentoId,
            p.LancamentoId is { } origem ? Receber(parcelas[origem].ToList(), hoje) : null));
    }

    private static RecebimentoVenda Receber(List<ParcelaVenda> parcelas, DateOnly hoje)
    {
        var abertas = parcelas.Where(p => !p.Recebida).ToList();
        var proximo = abertas.Count == 0 ? (DateOnly?)null : abertas.Min(p => p.Data);
        return new RecebimentoVenda(
            parcelas.Count,
            parcelas.Count - abertas.Count,
            parcelas.Where(p => p.Recebida).Sum(p => p.Valor),
            proximo,
            proximo < hoje);
    }

    private async Task<List<ParcelaVenda>> ParcelasAsync(List<Guid> lancamentoIds, CancellationToken cancelamento)
    {
        var origens = contexto.Lancamentos.IgnoreQueryFilters([Filtros.Excluidos]).Where(l => lancamentoIds.Contains(l.Id));
        return await (
            from origem in origens
            from l in contexto.Lancamentos
            where l.Id == origem.Id || (origem.RecorrenciaId != null && l.RecorrenciaId == origem.RecorrenciaId)
            where l.ExcluidoEm == null && !l.Estornado && l.EstornoDeId == null
            select new ParcelaVenda(origem.Id, l.Data, l.ConfirmadoEm != null, l.ValorCentavos))
            .ToListAsync(cancelamento);
    }

    private sealed record ParcelaVenda(Guid Origem, DateOnly Data, bool Recebida, long Valor);
}
