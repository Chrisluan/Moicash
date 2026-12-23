using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Cartoes;
using Dominio.Comum;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Cartoes;

public sealed class ServicoCartoes(
    FinancasContexto contexto,
    SessaoAtual sessao,
    ServicoQuadros quadros,
    AtribuidorFaturas atribuidor,
    CalendarioTenant calendario)
{
    private const int AnosAtras = 5;

    public bool PodeLer =>
        sessao.Nivel(Modulo.Cadastros) >= NivelAcesso.Leitura || sessao.Nivel(Modulo.Lancamentos) >= NivelAcesso.Leitura;

    public async Task<Pagina<CartaoResumo>> ListarAsync(Paginacao paginacao, CancellationToken cancelamento)
    {
        ExigirLeitura();
        var cartoes = await quadros.Visiveis()
            .AsNoTracking()
            .Where(c => paginacao.Cursor == null || c.Id > paginacao.Cursor)
            .OrderBy(c => c.Id)
            .Take(paginacao.Limite + 1)
            .ToListAsync(cancelamento);
        return Pagina.Montar(await ResumirAsync(cartoes, cancelamento), paginacao.Limite, c => c.Id);
    }

    public async Task<CartaoResumo> ObterAsync(Guid id, CancellationToken cancelamento)
    {
        ExigirLeitura();
        var cartao = await quadros.Visiveis().AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, cancelamento)
            ?? throw ErroAplicacao.NaoEncontrado();
        return (await ResumirAsync([cartao], cancelamento))[0];
    }

    public Task<CartaoResumo> CriarAsync(DadosCartao dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            if (sessao.Membro.Contas is not null)
            {
                throw ErroAplicacao.SemPermissao();
            }

            var id = dados.Id is { } informado && informado != Guid.Empty ? informado : Guid.CreateVersion7();
            var tenantId = sessao.Membro.TenantId;
            var cartao = new Cartao
            {
                TenantId = tenantId,
                Id = id,
                Conta = new Conta { TenantId = tenantId, Id = id, Tipo = TipoConta.Cartao },
            };
            cartao.DefinirCiclo(dados.DiaVencimento, dados.DiasFechamento);
            await PreencherAsync(cartao, dados, cancelamento);
            await DefinirInicioAsync(cartao, dados, cancelamento);
            contexto.Cartoes.Add(cartao);
            await contexto.SaveChangesAsync(cancelamento);
            return await ObterAsync(id, cancelamento);
        },
        cancelamento);

    public Task<CartaoResumo> AlterarAsync(Guid id, long rev, DadosCartao dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var cartao = await BuscarParaAlterarAsync(id, rev, cancelamento);
            await ExigirInicioLivreAsync(cartao, dados, cancelamento);
            var mudouCiclo = cartao.DiaVencimento != dados.DiaVencimento || cartao.DiasFechamento != dados.DiasFechamento;
            cartao.DefinirCiclo(dados.DiaVencimento, dados.DiasFechamento);
            await PreencherAsync(cartao, dados, cancelamento);
            await DefinirInicioAsync(cartao, dados, cancelamento);
            if (mudouCiclo)
            {
                await atribuidor.RedistribuirAsync(cartao, cancelamento);
            }

            contexto.Tocar(cartao);
            await contexto.SaveChangesAsync(cancelamento);
            return await ObterAsync(id, cancelamento);
        },
        cancelamento);

    public Task ExcluirAsync(Guid id, long rev, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var cartao = await BuscarParaAlterarAsync(id, rev, cancelamento);
            if (await EmUsoAsync(id, cancelamento))
            {
                throw ErroAplicacao.Conflito("em_uso", "Este cartão tem lançamentos. Arquive em vez de excluir");
            }

            contexto.RemoveRange(await contexto.Faturas.Where(f => f.ContaId == id).ToListAsync(cancelamento));
            contexto.Remove(cartao);
            contexto.Remove(cartao.Conta);
            return await contexto.SaveChangesAsync(cancelamento);
        },
        cancelamento);

    private async Task<List<CartaoResumo>> ResumirAsync(List<Cartao> cartoes, CancellationToken cancelamento)
    {
        var situacoes = sessao.Nivel(Modulo.Lancamentos) >= NivelAcesso.Leitura
            ? await quadros.SituarAsync(cartoes, cancelamento)
            : [];
        return cartoes.ConvertAll(c => CartaoResumo.De(c, situacoes.GetValueOrDefault(c.Id)));
    }

    private async Task PreencherAsync(Cartao cartao, DadosCartao dados, CancellationToken cancelamento)
    {
        var conta = cartao.Conta;
        var moeda = Conta.ValidarMoeda(dados.Moeda);
        if (moeda != conta.Moeda && await EmUsoAsync(cartao.Id, cancelamento))
        {
            throw ErroAplicacao.Conflito("moeda_em_uso", "A moeda não pode mudar depois do primeiro lançamento");
        }

        conta.Nome = Cadastro.ValidarNome(dados.Nome);
        conta.Moeda = moeda;
        conta.IncluirNoTotal = dados.IncluirNoTotal;
        conta.Arquivada = dados.Arquivada;
        cartao.DefinirLimite(dados.TipoLimite, dados.LimiteCentavos);
        cartao.DefinirPessoas(dados.Titular, dados.Adicionais);
        await DefinirPagamentoAsync(cartao, dados.ContaPagamentoId, cancelamento);
    }

    private async Task DefinirPagamentoAsync(Cartao cartao, Guid? contaId, CancellationToken cancelamento)
    {
        if (contaId is { } id)
        {
            var conta = await contexto.Contas.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, cancelamento);
            if (conta is null || (!sessao.PodeLerConta(id) && cartao.ContaPagamentoId != id))
            {
                throw ErroAplicacao.Invalido("referencia_invalida", "A conta de pagamento não existe neste espaço");
            }

            if (conta.Tipo == TipoConta.Cartao || conta.Moeda != cartao.Conta.Moeda)
            {
                throw ErroAplicacao.Invalido("conta_pagamento_invalida", "Pague com uma conta que não seja cartão e use a mesma moeda");
            }
        }

        cartao.ContaPagamentoId = contaId;
    }

    private async Task DefinirInicioAsync(Cartao cartao, DadosCartao dados, CancellationToken cancelamento)
    {
        if (Math.Abs((decimal)dados.SaldoAnteriorCentavos) > Cartao.LimiteMaximo)
        {
            throw ErroAplicacao.Invalido("valor_invalido", "Informe um saldo anterior válido");
        }

        var hoje = await calendario.HojeAsync(cancelamento);
        var primeira = dados.PrimeiraFatura is { } informada
            ? Cartao.Mes(informada)
            : cartao.PrimeiraFatura == default ? cartao.Ciclo(hoje) : cartao.PrimeiraFatura;
        if (primeira != cartao.PrimeiraFatura && (primeira < Cartao.Mes(hoje).AddYears(-AnosAtras) || primeira > cartao.Ciclo(hoje)))
        {
            throw ErroAplicacao.Invalido(
                "primeira_fatura_invalida", $"A primeira fatura deve estar entre {AnosAtras} anos atrás e a fatura atual");
        }

        cartao.PrimeiraFatura = primeira;
        cartao.Conta.SaldoInicialCentavos = -dados.SaldoAnteriorCentavos;
        cartao.Conta.SaldoInicialData = cartao.Fechamento(primeira.AddMonths(-1));
    }

    private async Task ExigirInicioLivreAsync(Cartao cartao, DadosCartao dados, CancellationToken cancelamento)
    {
        var mudouPrimeira = dados.PrimeiraFatura is { } informada && Cartao.Mes(informada) != cartao.PrimeiraFatura;
        var mudouSaldo = dados.SaldoAnteriorCentavos != -cartao.Conta.SaldoInicialCentavos;
        var fechada = (mudouPrimeira || mudouSaldo)
            && await contexto.Faturas.AnyAsync(f => f.ContaId == cartao.Id && f.Estado == EstadoFatura.Fechada, cancelamento);
        if (fechada || (mudouPrimeira && await EmUsoAsync(cartao.Id, cancelamento)))
        {
            throw ErroAplicacao.Conflito(
                "inicio_em_uso", "A primeira fatura não muda depois do primeiro lançamento, nem o saldo anterior depois de fechar uma fatura");
        }
    }

    private async Task<Cartao> BuscarParaAlterarAsync(Guid id, long rev, CancellationToken cancelamento)
    {
        var cartao = await quadros.Visiveis().SingleOrDefaultAsync(c => c.Id == id, cancelamento)
            ?? throw ErroAplicacao.NaoEncontrado();
        sessao.ExigirEscritaNaConta(id);
        RevEsperada.Conferir(cartao, rev);
        return cartao;
    }

    private async Task<bool> EmUsoAsync(Guid id, CancellationToken cancelamento) =>
        await contexto.Lancamentos.AnyAsync(l => l.ContaId == id, cancelamento)
        || await contexto.LancamentoItens.AnyAsync(i => i.ContaDestinoId == id, cancelamento);

    private async Task<T> GravarAsync<T>(Func<Task<T>> acao, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Cadastros, NivelAcesso.Escrita);
        return await contexto.ComTravaAsync(sessao.Membro.TenantId, acao, cancelamento);
    }

    private void ExigirLeitura()
    {
        if (!PodeLer)
        {
            throw ErroAplicacao.SemPermissao();
        }
    }
}
