using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Avisos;
using Dominio.Cadastros;
using Dominio.Cartoes;
using Dominio.Comum;
using Dominio.Investimentos;
using Dominio.Lancamentos;
using Dominio.Regras;
using Dominio.Transferencias;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Copias;

public sealed class ServicoRestauracao(
    FinancasContexto contexto,
    SessaoAtual sessao,
    ArmazemAnexos armazem,
    EsquemaCopia esquema,
    LeitorCopia leitor,
    TimeProvider relogio)
{
    private const int TamanhoLote = 1_000;

    private static readonly StringComparer Nomes =
        StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);

    private readonly Dictionary<Type, Dictionary<Guid, Guid>> trocas = [];

    private Guid TenantId => sessao.Membro.TenantId;

    public async Task<ResultadoRestauracao> RestaurarAsync(IFormFile arquivo, CancellationToken cancelamento)
    {
        sessao.ExigirAdministrador();
        await using var conteudo = arquivo.OpenReadStream();
        var gravados = new List<Guid>();
        try
        {
            await using var pacote = await ZipArchive.CreateAsync(conteudo, ZipArchiveMode.Read, true, null, cancelamento);
            var copia = await leitor.LerAsync(pacote, cancelamento);
            return await contexto.ComTravaAsync(TenantId, () => AplicarAsync(copia, pacote, gravados, cancelamento), cancelamento);
        }
        catch (InvalidDataException)
        {
            Desfazer(gravados);
            throw LeitorCopia.Invalida();
        }
        catch
        {
            Desfazer(gravados);
            throw;
        }
    }

    private static Guid Derivar(Guid id) => new(SHA256.HashData(id.ToByteArray()).AsSpan(0, 16));

    private void Desfazer(List<Guid> gravados) => gravados.ForEach(id => armazem.Apagar(TenantId, id));

    private async Task<ResultadoRestauracao> AplicarAsync(
        Copia copia,
        ZipArchive pacote,
        List<Guid> gravados,
        CancellationToken cancelamento)
    {
        var cadastros = await ContasAsync(copia.Contas, cancelamento);
        cadastros += await CategoriasAsync(copia.Categorias, cancelamento);
        cadastros += await NomeadosAsync(copia.Centros, cancelamento);
        cadastros += await NomeadosAsync(copia.Projetos, cancelamento);
        cadastros += await NomeadosAsync(copia.Tags, cancelamento);
        cadastros += await ContatosAsync(copia.Contatos, cancelamento);
        await CartoesAsync(copia.Cartoes, cancelamento);
        await FaturasAsync(copia.Faturas, cancelamento);
        var series = await SeriesAsync(copia.Recorrencias, cancelamento);
        var lancamentos = await LancamentosAsync(copia.Lancamentos, cancelamento);
        Partes(copia.Itens, i => lancamentos.ContainsKey(i.LancamentoId));
        Partes(copia.TagsLancamento, t => lancamentos.ContainsKey(t.LancamentoId));
        cadastros += await MetasAsync(copia, cancelamento);
        cadastros += await TransferenciasAsync(copia, cancelamento);
        cadastros += await RegrasAsync(copia.Regras, cancelamento);
        cadastros += await InvestimentosAsync(copia, cancelamento);
        await ImportacoesAsync(copia, lancamentos, cancelamento);
        await PreferenciaAsync(copia.Preferencia, cancelamento);
        var anexos = await AnexosAsync(copia, lancamentos, pacote, gravados, cancelamento);
        await contexto.SaveChangesAsync(cancelamento);
        return new ResultadoRestauracao(lancamentos.Count, cadastros, series, anexos, copia.Lancamentos.Count - lancamentos.Count);
    }

    private async Task<int> ContasAsync(List<Conta> contas, CancellationToken cancelamento)
    {
        var existentes = await contexto.Contas.AsNoTracking().ToListAsync(cancelamento);
        var porNome = existentes.ToDictionary(c => c.Nome, Nomes);
        return await IncluirAsync(
            contas,
            conta =>
            {
                if (porNome.GetValueOrDefault(conta.Nome) is not { } atual)
                {
                    return null;
                }

                return atual.Moeda == conta.Moeda && (atual.Tipo == TipoConta.Cartao) == (conta.Tipo == TipoConta.Cartao)
                    ? atual.Id
                    : throw ErroAplicacao.Conflito(
                        "conta_incompativel", $"Já existe aqui a conta {atual.Nome} com outra moeda ou outro tipo. Mude o nome dela e tente de novo");
            },
            cancelamento);
    }

    private async Task<int> NomeadosAsync<T>(List<T> registros, CancellationToken cancelamento)
        where T : Cadastro
    {
        var porNome = (await contexto.Set<T>().AsNoTracking().ToListAsync(cancelamento)).ToDictionary(c => c.Nome, c => (Guid?)c.Id, Nomes);
        return await IncluirAsync(registros, r => porNome.GetValueOrDefault(r.Nome), cancelamento);
    }

    private async Task<int> ContatosAsync(List<Contato> contatos, CancellationToken cancelamento)
    {
        var porDocumento = await contexto.Contatos.AsNoTracking()
            .Where(c => c.Documento != null)
            .ToDictionaryAsync(c => c.Documento!, c => (Guid?)c.Id, cancelamento);
        return await IncluirAsync(contatos, c => c.Documento is null ? null : porDocumento.GetValueOrDefault(c.Documento), cancelamento);
    }

    private async Task<int> CategoriasAsync(List<Categoria> categorias, CancellationToken cancelamento)
    {
        var existentes = await contexto.Categorias.AsNoTracking().ToListAsync(cancelamento);
        var incluidas = 0;
        var pendentes = categorias;
        while (pendentes.Count > 0)
        {
            var ids = pendentes.Select(c => c.Id).ToHashSet();
            var nivel = pendentes.Where(c => c.PaiId is not { } pai || !ids.Contains(pai)).ToList();
            if (nivel.Count == 0)
            {
                throw LeitorCopia.Invalida();
            }

            pendentes = pendentes.Except(nivel).ToList();
            incluidas += await IncluirAsync(
                nivel,
                c => existentes.Find(e => e.Tipo == c.Tipo && e.PaiId == c.PaiId && Nomes.Equals(e.Nome, c.Nome))?.Id,
                cancelamento);
        }

        return incluidas;
    }

    private async Task CartoesAsync(List<Cartao> cartoes, CancellationToken cancelamento)
    {
        var existentes = await contexto.Cartoes.IgnoreQueryFilters([Filtros.Excluidos]).Select(c => c.Id).ToListAsync(cancelamento);
        var mapa = Mapa(typeof(Cartao));
        foreach (var cartao in cartoes)
        {
            var original = cartao.Id;
            Religar(cartao);
            mapa[original] = cartao.Id;
            if (!existentes.Contains(cartao.Id))
            {
                Adicionar(cartao);
            }
        }
    }

    private async Task FaturasAsync(List<Fatura> faturas, CancellationToken cancelamento)
    {
        var existentes = await contexto.Faturas.AsNoTracking()
            .ToDictionaryAsync(f => (f.ContaId, f.Competencia), f => (Guid?)f.Id, cancelamento);
        await IncluirAsync(faturas, f => existentes.GetValueOrDefault((f.ContaId, f.Competencia)), cancelamento);
    }

    private async Task<int> SeriesAsync(List<Recorrencia> series, CancellationToken cancelamento)
    {
        foreach (var serie in series)
        {
            serie.Modelo = serie.Modelo is { } modelo ? Religar(modelo) : null;
        }

        return await IncluirAsync(series, _ => null, cancelamento);
    }

    private async Task<Dictionary<Guid, Lancamento>> LancamentosAsync(List<Lancamento> lancamentos, CancellationToken cancelamento)
    {
        var estornos = lancamentos.ToDictionary(l => l.Id, l => l.EstornoDeId);
        lancamentos.ForEach(l => l.EstornoDeId = null);
        var idsSeries = Mapa(typeof(Recorrencia)).Values.ToList();
        var ocorrencias = (await contexto.Lancamentos.IgnoreQueryFilters([Filtros.Excluidos]).AsNoTracking()
            .Where(l => l.RecorrenciaId != null && idsSeries.Contains(l.RecorrenciaId.Value))
            .Select(l => new { l.Id, l.RecorrenciaId, l.Seq, Ativa = l.ExcluidoEm == null })
            .ToListAsync(cancelamento)).ToDictionary(l => (l.RecorrenciaId, l.Seq));
        var originais = lancamentos.ToDictionary(l => l, l => l.Id);
        await IncluirAsync(
            lancamentos,
            l => l.RecorrenciaId is not null && ocorrencias.GetValueOrDefault((l.RecorrenciaId, l.Seq)) is { Ativa: true } atual ? atual.Id : null,
            cancelamento);
        var mapa = Mapa(typeof(Lancamento));
        var incluidos = lancamentos.Where(l => contexto.Entry(l).State == EntityState.Added).ToDictionary(l => originais[l]);
        await RecusarEstornosSoltosAsync(incluidos, estornos, cancelamento);
        foreach (var (original, lancamento) in incluidos)
        {
            lancamento.EstornoDeId = estornos[original] is { } estornado
                ? mapa.TryGetValue(estornado, out var destino) ? destino : throw LeitorCopia.Invalida()
                : null;
            if (ocorrencias.ContainsKey((lancamento.RecorrenciaId, lancamento.Seq)))
            {
                (lancamento.RecorrenciaId, lancamento.Seq) = (null, null);
            }
        }

        await AvancarSeriesAsync(incluidos.Values, cancelamento);
        return incluidos;
    }

    private async Task RecusarEstornosSoltosAsync(
        Dictionary<Guid, Lancamento> incluidos,
        Dictionary<Guid, Guid?> estornos,
        CancellationToken cancelamento)
    {
        var mapa = Mapa(typeof(Lancamento));
        var soltos = incluidos.Keys.Where(id => estornos[id] is { } original && !incluidos.ContainsKey(original)).ToList();
        var originais = soltos.ConvertAll(id => mapa.GetValueOrDefault(estornos[id]!.Value));
        var estornados = await contexto.Lancamentos.Where(l => originais.Contains(l.Id) && l.Estornado).Select(l => l.Id).ToListAsync(cancelamento);
        foreach (var id in soltos.Where(id => !estornados.Contains(mapa.GetValueOrDefault(estornos[id]!.Value))))
        {
            contexto.Entry(incluidos[id]).State = EntityState.Detached;
            incluidos.Remove(id);
        }
    }

    private async Task AvancarSeriesAsync(IEnumerable<Lancamento> incluidos, CancellationToken cancelamento)
    {
        var ultimas = incluidos.Where(l => l.RecorrenciaId is not null && l.Seq is not null)
            .GroupBy(l => l.RecorrenciaId!.Value)
            .ToDictionary(g => g.Key, g => g.Max(l => l.Seq!.Value));
        var ids = ultimas.Keys.ToList();
        var series = await contexto.Recorrencias.Where(r => ids.Contains(r.Id)).ToListAsync(cancelamento);
        foreach (var serie in series.Concat(contexto.Recorrencias.Local.Where(r => ultimas.ContainsKey(r.Id))).Distinct())
        {
            serie.UltimaSeq = Math.Max(serie.UltimaSeq, ultimas[serie.Id]);
        }
    }

    private async Task<int> MetasAsync(Copia copia, CancellationToken cancelamento)
    {
        var existentes = await contexto.Metas.AsNoTracking().ToListAsync(cancelamento);
        return await IncluirAsync(copia.Metas, m => existentes.Find(m.Sobrepoe)?.Id, cancelamento);
    }

    private async Task<int> TransferenciasAsync(Copia copia, CancellationToken cancelamento)
    {
        var contas = Mapa(typeof(Conta));
        copia.Transferencias.RemoveAll(t =>
            contas.TryGetValue(t.ContaOrigemId, out var origem) && contas.TryGetValue(t.ContaDestinoId, out var destino) && origem == destino);
        var incluidas = await IncluirAsync(copia.Transferencias, _ => null, cancelamento);
        var regras = Mapa(typeof(TransferenciaProgramada));
        copia.TransferenciasGeradas.RemoveAll(g => !regras.ContainsKey(g.RegraId));
        copia.TransferenciasGeradas.ForEach(Religar);
        var existentes = (await contexto.TransferenciasGeradas.AsNoTracking()
            .Select(g => new { g.EntradaId, g.RegraId })
            .ToListAsync(cancelamento)).Select(g => (g.EntradaId, g.RegraId)).ToHashSet();
        foreach (var gerada in copia.TransferenciasGeradas.Where(g => existentes.Add((g.EntradaId, g.RegraId))))
        {
            gerada.CriadoEm = relogio.GetUtcNow().UtcDateTime;
            AdicionarNovo(gerada);
        }

        return incluidas;
    }

    private async Task<int> RegrasAsync(List<RegraClassificacao> regras, CancellationToken cancelamento)
    {
        var existentes = await contexto.Regras.AsNoTracking().ToListAsync(cancelamento);
        return await IncluirAsync(regras, r => existentes.Find(e => Nomes.Equals(e.Nome, r.Nome) && e.CategoriaId == r.CategoriaId)?.Id, cancelamento);
    }

    private async Task<int> InvestimentosAsync(Copia copia, CancellationToken cancelamento)
    {
        var cambios = await contexto.Cambios.AsNoTracking().ToListAsync(cancelamento);
        await IncluirAsync(copia.Cambios, c => cambios.Find(e => e.Moeda == c.Moeda && e.Data == c.Data)?.Id, cancelamento);
        var ativos = await contexto.Ativos.AsNoTracking().ToListAsync(cancelamento);
        var incluidos = await IncluirAsync(
            copia.Ativos,
            ativo =>
            {
                var atual = ativos.Find(e => e.Codigo != null && e.Codigo == ativo.Codigo) ?? ativos.Find(e => Nomes.Equals(e.Nome, ativo.Nome));
                return atual is null || (atual.Classe == ativo.Classe && atual.Moeda == ativo.Moeda)
                    ? atual?.Id
                    : throw ErroAplicacao.Conflito(
                        "investimento_incompativel", $"Já existe aqui o investimento {atual.Nome} com outra classe ou moeda. Mude o nome ou o código dele e tente de novo");
            },
            cancelamento);
        await IncluirAsync(copia.Operacoes, _ => null, cancelamento);
        var cotacoes = await contexto.Cotacoes.AsNoTracking().ToListAsync(cancelamento);
        await IncluirAsync(copia.Cotacoes, c => cotacoes.Find(e => e.AtivoId == c.AtivoId && e.Data == c.Data)?.Id, cancelamento);
        var alvos = await contexto.AlvosAlocacao.AsNoTracking().ToListAsync(cancelamento);
        if (alvos.Sum(a => a.Percentual) == 0)
        {
            await IncluirAsync(copia.Alvos, a => alvos.Find(e => e.Classe == a.Classe)?.Id, cancelamento);
        }

        await ConferirPosicoesAsync(ativos, cancelamento);
        return incluidos;
    }

    private async Task ConferirPosicoesAsync(List<Ativo> existentes, CancellationToken cancelamento)
    {
        var novas = contexto.Operacoes.Local.ToList();
        var operacoes = (await contexto.Operacoes.AsNoTracking().ToListAsync(cancelamento)).Concat(novas).ToLookup(o => o.AtivoId);
        foreach (var ativo in existentes.Concat(contexto.Ativos.Local.ToList()))
        {
            Posicao.Calcular(ativo, operacoes[ativo.Id]);
        }
    }

    private async Task ImportacoesAsync(Copia copia, Dictionary<Guid, Lancamento> lancamentos, CancellationToken cancelamento)
    {
        var novas = copia.Importacoes.Where(i => lancamentos.ContainsKey(i.LancamentoId)).ToList();
        novas.ForEach(Religar);
        var existentes = (await contexto.Importacoes.AsNoTracking()
            .Select(i => new { i.ContaId, i.Chave })
            .ToListAsync(cancelamento)).Select(i => (i.ContaId, i.Chave)).ToHashSet();
        foreach (var importacao in novas.Where(i => existentes.Add((i.ContaId, i.Chave))))
        {
            importacao.CriadoEm = relogio.GetUtcNow().UtcDateTime;
            AdicionarNovo(importacao);
        }
    }

    private async Task PreferenciaAsync(PreferenciaCopiada? copiada, CancellationToken cancelamento)
    {
        var membroId = sessao.Membro.Id;
        if (copiada is null || await contexto.Preferencias.AnyAsync(p => p.MembroId == membroId, cancelamento))
        {
            return;
        }

        var preferencia = new Preferencia { TenantId = TenantId, Id = Guid.CreateVersion7(), MembroId = membroId };
        preferencia.Definir(copiada.Painel, copiada.AvisarVencimentos, copiada.AvisarPorEmail, copiada.AntecedenciaDias, copiada.Hora);
        contexto.Add(preferencia);
    }

    private async Task<int> AnexosAsync(
        Copia copia,
        Dictionary<Guid, Lancamento> lancamentos,
        ZipArchive pacote,
        List<Guid> gravados,
        CancellationToken cancelamento)
    {
        foreach (var anexo in copia.Anexos.Where(a => lancamentos.ContainsKey(a.LancamentoId)))
        {
            var (conteudo, tipo) = await LeitorCopia.LerAnexoAsync(pacote, anexo.Id, cancelamento);
            await using (conteudo)
            {
                Religar(anexo);
                AdicionarNovo(anexo);
                anexo.Nome = Dominio.Anexos.Anexo.LimparNome(anexo.Nome);
                anexo.TipoConteudo = tipo;
                anexo.TamanhoBytes = conteudo.Length;
                gravados.Add(anexo.Id);
                await armazem.GravarAsync(TenantId, anexo.Id, conteudo, cancelamento);
            }
        }

        return gravados.Count;
    }

    private void Partes<T>(List<T> partes, Predicate<T> doIncluido)
        where T : class, IDoTenant
    {
        foreach (var parte in partes.FindAll(doIncluido))
        {
            Religar(parte);
            AdicionarNovo(parte);
        }
    }

    private async Task<int> IncluirAsync<T>(List<T> registros, Func<T, Guid?> equivalente, CancellationToken cancelamento)
        where T : EntidadeTenant
    {
        var mapa = Mapa(typeof(T));
        registros.ForEach(Religar);
        var incluidos = 0;
        var pendentes = registros.ConvertAll(r => (Registro: r, Candidato: r.Id));
        while (pendentes.Count > 0)
        {
            var estados = await EstadosAsync<T>(pendentes.ConvertAll(p => p.Candidato), cancelamento);
            var excluidos = new List<(T Registro, Guid Candidato)>();
            foreach (var (registro, candidato) in pendentes)
            {
                var conhecido = estados.TryGetValue(candidato, out var ativo);
                if ((conhecido && ativo ? candidato : equivalente(registro)) is { } existente)
                {
                    mapa[registro.Id] = existente;
                }
                else if (conhecido)
                {
                    excluidos.Add((registro, Derivar(candidato)));
                }
                else
                {
                    mapa[registro.Id] = candidato;
                    registro.Id = candidato;
                    Adicionar(registro);
                    incluidos++;
                }
            }

            pendentes = excluidos;
        }

        return incluidos;
    }

    private async Task<Dictionary<Guid, bool>> EstadosAsync<T>(List<Guid> ids, CancellationToken cancelamento)
        where T : EntidadeTenant
    {
        var estados = new Dictionary<Guid, bool>();
        foreach (var lote in ids.Chunk(TamanhoLote))
        {
            var encontrados = await contexto.Set<T>().IgnoreQueryFilters([Filtros.Excluidos]).AsNoTracking()
                .Where(r => lote.Contains(r.Id))
                .Select(r => new { r.Id, Ativo = r.ExcluidoEm == null })
                .ToListAsync(cancelamento);
            encontrados.ForEach(r => estados[r.Id] = r.Ativo);
        }

        return estados;
    }

    private Dictionary<Guid, Guid> Mapa(Type tipo) =>
        trocas.TryGetValue(tipo, out var mapa) ? mapa : trocas[tipo] = [];

    private void Religar<T>(T registro)
        where T : class, IDoTenant
    {
        foreach (var ligacao in esquema.Ligacoes(typeof(T)))
        {
            if (ligacao.Ler(registro) is { } id)
            {
                ligacao.Trocar(registro, Mapa(ligacao.Alvo).TryGetValue(id, out var destino) ? destino : throw LeitorCopia.Invalida());
            }
        }
    }

    private ModeloLancamento Religar(ModeloLancamento modelo)
    {
        Guid? Trocar<T>(Guid? id) => id is { } atual ? Mapa(typeof(T)).GetValueOrDefault(atual, atual) : null;
        return modelo with
        {
            ContaId = Trocar<Conta>(modelo.ContaId)!.Value,
            ContatoId = Trocar<Contato>(modelo.ContatoId),
            TagIds = modelo.TagIds.Select(t => Trocar<Tag>(t)!.Value).Distinct().ToList(),
            Itens = modelo.Itens.Select(i => i with
            {
                CategoriaId = Trocar<Categoria>(i.CategoriaId),
                CentroId = Trocar<Centro>(i.CentroId),
                ProjetoId = Trocar<Projeto>(i.ProjetoId),
                ContaDestinoId = Trocar<Conta>(i.ContaDestinoId),
            }).ToList(),
        };
    }

    private void AdicionarNovo<T>(T registro)
        where T : class, IDoTenant
    {
        registro.Id = Guid.CreateVersion7();
        Adicionar(registro);
    }

    private void Adicionar<T>(T registro)
        where T : class, IDoTenant
    {
        registro.TenantId = TenantId;
        contexto.Entry(registro).State = EntityState.Added;
    }
}
