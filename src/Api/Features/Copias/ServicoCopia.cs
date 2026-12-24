using System.IO.Compression;
using System.Text.Json;
using Api.Features.Relatorios;
using Api.Infra;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Cadastros;
using Dominio.Cartoes;
using Dominio.Comum;
using Dominio.Lancamentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Copias;

public sealed class ServicoCopia(FinancasContexto contexto, SessaoAtual sessao, ArmazemAnexos armazem, EsquemaCopia esquema)
{
    private const int TamanhoBuffer = 81_920;

    public async Task<Stream> GerarAsync(DateOnly? de, DateOnly? ate, CancellationToken cancelamento)
    {
        sessao.ExigirAdministrador();
        if (de.HasValue != ate.HasValue)
        {
            throw ErroAplicacao.Invalido("periodo_invalido", "Informe o início e o fim do período");
        }

        var copia = await LerAsync(cancelamento);
        if (de is { } inicio && ate is { } fim)
        {
            var periodo = Periodo.Validar(inicio, fim);
            Recortar(copia, periodo.De, periodo.Ate);
        }

        Podar(copia);
        var arquivo = new FileStream(
            Path.Combine(Path.GetTempPath(), $"moicash-copia-{Guid.NewGuid():N}"),
            FileMode.CreateNew,
            FileAccess.ReadWrite,
            FileShare.None,
            TamanhoBuffer,
            FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        try
        {
            await EscreverAsync(arquivo, copia, cancelamento);
            arquivo.Position = 0;
            return arquivo;
        }
        catch
        {
            await arquivo.DisposeAsync();
            throw;
        }
    }

    private static void Recortar(Copia copia, DateOnly de, DateOnly ate)
    {
        var doPeriodo = copia.Lancamentos.Where(l => l.Data >= de && l.Data <= ate).ToList();
        var series = doPeriodo.Select(l => l.RecorrenciaId).OfType<Guid>().ToHashSet();
        var mantidos = doPeriodo.Concat(copia.Lancamentos.Where(l => l.Data > ate && l.RecorrenciaId is { } serie && series.Contains(serie)))
            .Select(l => l.Id)
            .ToHashSet();
        var estornados = copia.Lancamentos.Where(l => l.EstornoDeId is not null && mantidos.Contains(l.Id)).Select(l => l.EstornoDeId!.Value);
        var estornos = copia.Lancamentos.Where(l => l.EstornoDeId is { } original && mantidos.Contains(original)).Select(l => l.Id);
        mantidos.UnionWith(estornados.Concat(estornos).ToList());

        AbrirSaldos(copia, copia.Lancamentos.Where(l => l.Data < de && !mantidos.Contains(l.Id)).ToDictionary(l => l.Id), de);
        copia.Lancamentos.RemoveAll(l => !mantidos.Contains(l.Id));
        copia.Recorrencias.RemoveAll(r => !series.Contains(r.Id));
        var usadas = copia.Lancamentos.Select(l => l.FaturaId).OfType<Guid>().ToHashSet();
        copia.Faturas.RemoveAll(f => !usadas.Contains(f.Id));
        var primeiras = copia.Faturas.GroupBy(f => f.ContaId).ToDictionary(g => g.Key, g => g.Min(f => f.Competencia));
        foreach (var cartao in copia.Cartoes)
        {
            var primeira = primeiras.GetValueOrDefault(cartao.Id, cartao.Ciclo(de));
            cartao.PrimeiraFatura = primeira > cartao.PrimeiraFatura ? primeira : cartao.PrimeiraFatura;
        }
    }

    private static void AbrirSaldos(Copia copia, Dictionary<Guid, Lancamento> anteriores, DateOnly de)
    {
        var contas = copia.Contas.ToDictionary(c => c.Id);
        foreach (var lancamento in anteriores.Values)
        {
            if (contas.TryGetValue(lancamento.ContaId, out var conta) && (lancamento.ConfirmadoEm is not null || conta.Tipo == TipoConta.Cartao))
            {
                conta.SaldoInicialCentavos += lancamento.ValorCentavos;
            }
        }

        foreach (var item in copia.Itens)
        {
            if (item.ContaDestinoId is { } destino
                && contas.TryGetValue(destino, out var conta)
                && anteriores.GetValueOrDefault(item.LancamentoId)?.ConfirmadoEm is not null)
            {
                conta.SaldoInicialCentavos += item.ValorDestinoCentavos ?? 0;
            }
        }

        foreach (var conta in copia.Contas.Where(c => c.SaldoInicialData < de))
        {
            conta.SaldoInicialData = de;
        }
    }

    private void Podar(Copia copia)
    {
        var presentes = copia.Listas().Where(l => l.Count > 0).ToDictionary(l => l[0].GetType(), l => l.Select(r => r.Id).ToHashSet());
        bool Falta(Ligacao ligacao, object registro) =>
            ligacao.Ler(registro) is { } id && !(presentes.TryGetValue(ligacao.Alvo, out var ids) && ids.Contains(id));

        void Limpar<T>(List<T> registros)
            where T : class, IDoTenant
        {
            var ligacoes = esquema.Ligacoes(typeof(T));
            registros.RemoveAll(r => ligacoes.Exists(l => !l.Opcional && Falta(l, r)));
            if (registros.Count > 0)
            {
                presentes[typeof(T)] = registros.Select(r => r.Id).ToHashSet();
            }

            foreach (var registro in registros)
            {
                ligacoes.Where(l => l.Opcional && Falta(l, registro)).ToList().ForEach(l => l.Trocar(registro, null));
            }
        }

        copia.Anexos.RemoveAll(a =>
        {
            using var conteudo = armazem.Abrir(sessao.Membro.TenantId, a.Id);
            return conteudo is null;
        });
        Limpar(copia.Categorias);
        Limpar(copia.Cartoes);
        Limpar(copia.Faturas);
        Limpar(copia.Lancamentos);
        Limpar(copia.Itens);
        Limpar(copia.TagsLancamento);
        Limpar(copia.Metas);
        Limpar(copia.Anexos);
        Limpar(copia.Importacoes);
        Limpar(copia.Transferencias);
        Limpar(copia.TransferenciasGeradas);
        Limpar(copia.Regras);
        copia.Regras.RemoveAll(r => r is { CategoriaId: null, CentroId: null, ProjetoId: null, ContatoId: null });
        copia.Metas.RemoveAll(m => m.Tipo is not (Dominio.Metas.TipoMeta.Economia or Dominio.Metas.TipoMeta.Investimento) && m.AlvoId is null);
    }

    private async Task<Copia> LerAsync(CancellationToken cancelamento)
    {
        await using var retrato = await contexto.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, cancelamento);
        var membroId = sessao.Membro.Id;
        var preferencia = await contexto.Preferencias.AsNoTracking().SingleOrDefaultAsync(p => p.MembroId == membroId, cancelamento);
        return new Copia
        {
            Versao = Copia.VersaoAtual,
            Preferencia = preferencia is null
                ? null
                : new PreferenciaCopiada(
                    preferencia.Painel,
                    preferencia.AvisarVencimentos,
                    preferencia.AvisarPorEmail,
                    preferencia.AntecedenciaDias,
                    preferencia.Hora),
            Contas = await TodosAsync(contexto.Contas, cancelamento),
            Categorias = await TodosAsync(contexto.Categorias, cancelamento),
            Centros = await TodosAsync(contexto.Centros, cancelamento),
            Projetos = await TodosAsync(contexto.Projetos, cancelamento),
            Contatos = await TodosAsync(contexto.Contatos, cancelamento),
            Tags = await TodosAsync(contexto.Tags, cancelamento),
            Cartoes = await TodosAsync(contexto.Cartoes, cancelamento),
            Faturas = await TodosAsync(contexto.Faturas, cancelamento),
            Recorrencias = await TodosAsync(contexto.Recorrencias, cancelamento),
            Lancamentos = await TodosAsync(contexto.Lancamentos, cancelamento),
            Itens = await TodosAsync(contexto.LancamentoItens, cancelamento),
            TagsLancamento = await TodosAsync(contexto.LancamentoTags, cancelamento),
            Metas = await TodosAsync(contexto.Metas, cancelamento),
            Anexos = await TodosAsync(contexto.Anexos, cancelamento),
            Importacoes = await TodosAsync(contexto.Importacoes, cancelamento),
            Transferencias = await TodosAsync(contexto.Transferencias, cancelamento),
            TransferenciasGeradas = await TodosAsync(contexto.TransferenciasGeradas, cancelamento),
            Regras = await TodosAsync(contexto.Regras, cancelamento),
            Cambios = await TodosAsync(contexto.Cambios, cancelamento),
            Ativos = await TodosAsync(contexto.Ativos, cancelamento),
            Operacoes = await TodosAsync(contexto.Operacoes, cancelamento),
            Cotacoes = await TodosAsync(contexto.Cotacoes, cancelamento),
            Alvos = await TodosAsync(contexto.AlvosAlocacao, cancelamento),
        };
    }

    private static Task<List<T>> TodosAsync<T>(IQueryable<T> registros, CancellationToken cancelamento)
        where T : class, IDoTenant =>
        registros.AsNoTracking().OrderBy(r => r.Id).ToListAsync(cancelamento);

    private async Task EscreverAsync(Stream arquivo, Copia copia, CancellationToken cancelamento)
    {
        await using var pacote = new ZipArchive(arquivo, ZipArchiveMode.Create, true);
        await using (var dados = await pacote.CreateEntry(Copia.NomeDados).OpenAsync(cancelamento))
        {
            await JsonSerializer.SerializeAsync(dados, copia, esquema.Json, cancelamento);
        }

        foreach (var anexo in copia.Anexos)
        {
            await using var origem = armazem.Abrir(sessao.Membro.TenantId, anexo.Id);
            if (origem is not null)
            {
                await using var destino = await pacote.CreateEntry(Copia.NomeAnexo(anexo.Id), CompressionLevel.NoCompression).OpenAsync(cancelamento);
                await origem.CopyToAsync(destino, cancelamento);
            }
        }
    }
}
