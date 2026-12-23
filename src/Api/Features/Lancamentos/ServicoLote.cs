using Api.Features.Cartoes;
using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Comum;
using Dominio.Lancamentos;

namespace Api.Features.Lancamentos;

public sealed class ServicoLote(
    FinancasContexto contexto,
    SessaoAtual sessao,
    AcervoLancamentos acervo,
    ValidadorLancamento validador,
    ServicoLancamentos lancamentos,
    ServicoSituacao situacao,
    AtribuidorFaturas atribuidor,
    TimeProvider relogio)
{
    public Task AplicarAsync(DadosLote dados, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Escrita);
        if (dados.Acao == AcaoLote.Editar && dados.Edicao is null)
        {
            throw ErroAplicacao.Invalido("edicao_ausente", "Informe o que deve mudar");
        }

        return contexto.ComTravaAsync(
            sessao.Membro.TenantId,
            async () =>
            {
                foreach (var alvo in dados.Alvos.DistinctBy(a => a.Id))
                {
                    var lancamento = await acervo.BuscarParaAlterarAsync(alvo.Id, alvo.Rev, cancelamento);
                    await AplicarAsync(lancamento, dados, cancelamento);
                }

                return await contexto.SaveChangesAsync(cancelamento);
            },
            cancelamento);
    }

    private Task AplicarAsync(Lancamento lancamento, DadosLote dados, CancellationToken cancelamento) => dados.Acao switch
    {
        AcaoLote.Confirmar => situacao.ConfirmarAsync(lancamento, new ConfirmacaoLancamento(), cancelamento),
        AcaoLote.Excluir => lancamentos.ExcluirUmAsync(lancamento, cancelamento),
        _ => EditarAsync(lancamento, dados.Edicao!, cancelamento),
    };

    private async Task EditarAsync(Lancamento lancamento, EdicaoLote edicao, CancellationToken cancelamento)
    {
        lancamento.ExigirEditavel();
        await atribuidor.ExigirAbertaAsync(lancamento, cancelamento);
        var atual = lancamento.ComoModelo();
        var novo = atual with
        {
            ContaId = edicao.ContaId ?? atual.ContaId,
            ContatoId = edicao.ContatoId ?? atual.ContatoId,
            FormaPagamento = edicao.FormaPagamento ?? atual.FormaPagamento,
            Itens = atual.Itens.Select(i => i with
            {
                CategoriaId = i.Tipo == TipoItem.Transferencia ? null : edicao.CategoriaId ?? i.CategoriaId,
                CentroId = edicao.CentroId ?? i.CentroId,
                ProjetoId = edicao.ProjetoId ?? i.ProjetoId,
            }).ToList(),
        };
        acervo.Aplicar(lancamento, await validador.ValidarAsync(novo, lancamento, cancelamento), relogio.GetUtcNow().UtcDateTime);
        if (edicao.ContaId is null || edicao.ContaId == atual.ContaId)
        {
            await atribuidor.ReatribuirAsync(lancamento, cancelamento);
        }
        else
        {
            await atribuidor.AtribuirAsync([lancamento], null, cancelamento);
        }
    }
}
