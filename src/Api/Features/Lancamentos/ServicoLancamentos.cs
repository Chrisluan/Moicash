using Api.Features.Cadastros;
using Api.Features.Cartoes;
using Api.Infra;
using Api.Infra.Seguranca;
using Api.Infra.Web;
using Dados;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Lancamentos;

public sealed class ServicoLancamentos(
    FinancasContexto contexto,
    SessaoAtual sessao,
    AcervoLancamentos acervo,
    ValidadorLancamento validador,
    GeradorSeries gerador,
    AtribuidorFaturas atribuidor,
    CalendarioTenant calendario,
    ServicoCategorias categorias,
    TimeProvider relogio)
{
    private DateTime Agora => relogio.GetUtcNow().UtcDateTime;

    public async Task<PaginaLancamentos> ListarAsync(ConsultaLancamentos consulta, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        var hoje = await calendario.HojeAsync(cancelamento);
        var filtrados = await FiltrarAsync(acervo.Visiveis(), consulta, hoje, cancelamento);
        if (CursorData.Ler(consulta.Cursor) is { } cursor)
        {
            filtrados = filtrados.Where(l => l.Data < cursor.Data
                || (l.Data == cursor.Data && (l.Ordem < cursor.Ordem || (l.Ordem == cursor.Ordem && l.Id < cursor.Id))));
        }

        var itens = await filtrados
            .AsNoTracking()
            .OrderByDescending(l => l.Data).ThenByDescending(l => l.Ordem).ThenByDescending(l => l.Id)
            .Take(consulta.Limite + 1)
            .ToListAsync(cancelamento);
        var visiveis = itens.Take(consulta.Limite).ToList();
        var proximo = itens.Count > consulta.Limite
            ? new CursorData(visiveis[^1].Data, visiveis[^1].Ordem, visiveis[^1].Id).ToString()
            : null;
        return new PaginaLancamentos(visiveis.ConvertAll(l => LancamentoResumo.De(l, hoje)), proximo);
    }

    public async Task<List<LancamentoResumo>> ListarTodosAsync(
        ConsultaLancamentos consulta,
        int maximo,
        CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        var hoje = await calendario.HojeAsync(cancelamento);
        var filtrados = await FiltrarAsync(acervo.Visiveis(), consulta, hoje, cancelamento);
        if (await filtrados.CountAsync(cancelamento) > maximo)
        {
            throw ErroAplicacao.Invalido("exportacao_grande", $"Escolha um período com até {maximo} lançamentos");
        }

        var itens = await filtrados.AsNoTracking().OrderBy(l => l.Data).ThenBy(l => l.Ordem).ThenBy(l => l.Id).ToListAsync(cancelamento);
        return itens.ConvertAll(l => LancamentoResumo.De(l, hoje));
    }

    public Task<LancamentoResumo> ObterAsync(Guid id, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Leitura);
        return acervo.ResumirAsync(id, cancelamento);
    }

    public Task<LancamentoResumo> CriarAsync(DadosLancamento dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            ValidadorLancamento.ExigirDatas(dados.DataPrevista, dados.DataEfetiva, dados.DataCompetencia);
            var modelo = await validador.ValidarAsync(dados.ComoModelo(), null, cancelamento);
            var hoje = await calendario.HojeAsync(cancelamento);
            var criados = dados.Recorrencia is { } recorrencia
                ? CriarSerie(dados, recorrencia, modelo, hoje)
                : [acervo.Novo(dados.Id, modelo, Agora)];
            var lancamento = criados[0];
            if (dados.Recorrencia is null)
            {
                lancamento.Datar(dados.DataPrevista, dados.DataCompetencia ?? dados.DataPrevista);
            }

            lancamento.Efetivar(dados.DataEfetiva, hoje, Agora);
            await atribuidor.AtribuirAsync(criados, dados.Fatura, cancelamento);
            await contexto.SaveChangesAsync(cancelamento);
            return await acervo.ResumirAsync(lancamento.Id, cancelamento);
        },
        cancelamento);

    public Task<LancamentoResumo> AlterarAsync(Guid id, long rev, DadosLancamento dados, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            if (dados.Recorrencia is not null)
            {
                throw ErroAplicacao.Invalido("recorrencia_so_na_criacao", "A recorrência só pode ser definida ao criar o lançamento");
            }

            ValidadorLancamento.ExigirDatas(dados.DataPrevista, dados.DataEfetiva, dados.DataCompetencia);
            var lancamento = await acervo.BuscarParaAlterarAsync(id, rev, cancelamento);
            lancamento.ExigirEditavel();
            await atribuidor.ExigirAbertaAsync(lancamento, cancelamento);
            var modelo = await validador.ValidarAsync(dados.ComoModelo(), lancamento, cancelamento);
            var hoje = await calendario.HojeAsync(cancelamento);
            var competencia = dados.DataCompetencia ?? dados.DataPrevista;
            List<Lancamento> alterados;
            if (dados.Escopo == EscopoSerie.Este || lancamento.Recorrencia is null)
            {
                acervo.Aplicar(lancamento, modelo, Agora);
                lancamento.Datar(dados.DataPrevista, competencia);
                alterados = [lancamento];
            }
            else
            {
                alterados = await AlterarSerieAsync(lancamento, modelo, dados.DataPrevista, competencia, dados.Escopo, cancelamento);
            }

            lancamento.Efetivar(dados.DataEfetiva, hoje, Agora);
            await atribuidor.AtribuirAsync(alterados, dados.Fatura, cancelamento);
            await contexto.SaveChangesAsync(cancelamento);
            return await acervo.ResumirAsync(id, cancelamento);
        },
        cancelamento);

    public Task ExcluirAsync(Guid id, long rev, EscopoSerie escopo, CancellationToken cancelamento) => GravarAsync(
        async () =>
        {
            var lancamento = await acervo.BuscarParaAlterarAsync(id, rev, cancelamento);
            if (escopo == EscopoSerie.Este || lancamento.Recorrencia is not { } serie)
            {
                await ExcluirUmAsync(lancamento, cancelamento);
            }
            else
            {
                await atribuidor.ExigirAbertaAsync(lancamento, cancelamento);
                foreach (var alvo in await AlvosAsync(lancamento, escopo, cancelamento))
                {
                    alvo.Excluir(Agora);
                }

                serie.Encerrada = true;
            }

            return await contexto.SaveChangesAsync(cancelamento);
        },
        cancelamento);

    public async Task ExcluirUmAsync(Lancamento lancamento, CancellationToken cancelamento)
    {
        await atribuidor.ExigirAbertaAsync(lancamento, cancelamento);
        lancamento.Excluir(Agora);
        if (lancamento.EstornoDeId is { } originalId)
        {
            var original = await contexto.Lancamentos.SingleAsync(l => l.Id == originalId, cancelamento);
            original.Estornado = false;
        }
    }

    private async Task<T> GravarAsync<T>(Func<Task<T>> acao, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Lancamentos, NivelAcesso.Escrita);
        return await contexto.ComTravaAsync(sessao.Membro.TenantId, acao, cancelamento);
    }

    private List<Lancamento> CriarSerie(DadosLancamento dados, DadosRecorrencia recorrencia, ModeloLancamento modelo, DateOnly hoje)
    {
        Recorrencia.ValidarParcelas(recorrencia.Tipo, recorrencia.Parcelas);
        if (dados.DataPrevista < hoje.AddYears(-1) || dados.DataPrevista > hoje.AddYears(10))
        {
            throw ErroAplicacao.Invalido("inicio_invalido", "A série deve começar entre um ano atrás e dez anos à frente");
        }

        var serie = new Recorrencia
        {
            TenantId = sessao.Membro.TenantId,
            Id = Guid.CreateVersion7(),
            Tipo = recorrencia.Tipo,
            Frequencia = recorrencia.Frequencia,
            FimDeSemana = recorrencia.FimDeSemana,
            Parcelas = recorrencia.Parcelas,
            Ancora = dados.DataPrevista,
            AncoraCompetencia = dados.DataCompetencia ?? dados.DataPrevista,
            Modelo = recorrencia.Tipo == TipoRecorrencia.Fixa ? modelo : null,
        };
        contexto.Recorrencias.Add(serie);
        return gerador.Gerar(serie, modelo, hoje, dados.Id);
    }

    private async Task<List<Lancamento>> AlterarSerieAsync(
        Lancamento lancamento,
        ModeloLancamento modelo,
        DateOnly prevista,
        DateOnly competencia,
        EscopoSerie escopo,
        CancellationToken cancelamento)
    {
        var serie = lancamento.Recorrencia!;
        var alvos = await AlvosAsync(lancamento, escopo, cancelamento);
        var mudouData = prevista != lancamento.DataPrevista || competencia != lancamento.DataCompetencia;
        if (mudouData)
        {
            serie.Reancorar(lancamento.Seq!.Value, prevista, competencia);
        }

        foreach (var alvo in alvos)
        {
            acervo.Aplicar(alvo, modelo, Agora);
            if (mudouData)
            {
                alvo.Datar(serie.DataDe(alvo.Seq!.Value), serie.CompetenciaDe(alvo.Seq.Value));
            }
        }

        if (serie.Tipo == TipoRecorrencia.Fixa)
        {
            serie.Modelo = modelo;
            alvos.AddRange(gerador.Gerar(serie, modelo, await calendario.HojeAsync(cancelamento)));
        }

        return [lancamento, .. alvos.Where(a => a.Id != lancamento.Id)];
    }

    private async Task<List<Lancamento>> AlvosAsync(Lancamento lancamento, EscopoSerie escopo, CancellationToken cancelamento)
    {
        if (lancamento.ConfirmadoEm is not null)
        {
            throw ErroAplicacao.Conflito("confirmado_em_serie", "Este lançamento já foi confirmado. Altere somente este");
        }

        var minimo = escopo == EscopoSerie.Todos ? 0 : lancamento.Seq!.Value;
        var alvos = await acervo.Completos()
            .Where(l => l.RecorrenciaId == lancamento.RecorrenciaId && l.ConfirmadoEm == null && l.Seq >= minimo)
            .ToListAsync(cancelamento);
        alvos.ForEach(validador.ExigirEscrita);
        return alvos;
    }

    private async Task<IQueryable<Lancamento>> FiltrarAsync(
        IQueryable<Lancamento> lancamentos,
        ConsultaLancamentos filtro,
        DateOnly hoje,
        CancellationToken cancelamento)
    {
        var tipo = EnumConsulta.Ler<TipoItem>(filtro.Tipo);
        lancamentos = lancamentos
            .Where(l => filtro.De == null || l.Data >= filtro.De)
            .Where(l => filtro.Ate == null || l.Data <= filtro.Ate)
            .Where(l => filtro.ContatoId == null || l.ContatoId == filtro.ContatoId)
            .Where(l => filtro.ContaId == null || l.ContaId == filtro.ContaId || l.Itens.Any(i => i.ContaDestinoId == filtro.ContaId))
            .Where(l => filtro.CentroId == null || l.Itens.Any(i => i.CentroId == filtro.CentroId))
            .Where(l => filtro.ProjetoId == null || l.Itens.Any(i => i.ProjetoId == filtro.ProjetoId))
            .Where(l => filtro.FaturaId == null || l.FaturaId == filtro.FaturaId)
            .Where(l => filtro.TagId == null || l.Tags.Any(t => t.TagId == filtro.TagId))
            .Where(l => tipo == null || l.Itens.Any(i => i.Tipo == tipo));
        if (filtro.CategoriaId is { } categoriaId)
        {
            var ids = Categoria.ComDescendentes(categoriaId, await categorias.PaisAsync(cancelamento)).ToList();
            lancamentos = lancamentos.Where(l => l.Itens.Any(i => i.CategoriaId != null && ids.Contains(i.CategoriaId.Value)));
        }

        if (!string.IsNullOrWhiteSpace(filtro.Busca))
        {
            var texto = filtro.Busca.Trim();
            lancamentos = lancamentos.Where(l => l.Descricao.Contains(texto));
        }

        return EnumConsulta.Ler<StatusLancamento>(filtro.Status) switch
        {
            StatusLancamento.Conciliado => lancamentos.Where(l => l.ConciliadoEm != null),
            StatusLancamento.Confirmado => lancamentos.Where(l => l.ConfirmadoEm != null && l.ConciliadoEm == null),
            StatusLancamento.Pendente => lancamentos.Where(l => l.ConfirmadoEm == null && l.DataPrevista < hoje),
            StatusLancamento.Agendado => lancamentos.Where(l => l.ConfirmadoEm == null && l.DataPrevista >= hoje),
            _ => lancamentos,
        };
    }
}
