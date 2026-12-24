using System.IO.Compression;
using System.Text.Json;
using Api.Features.Lancamentos;
using Dominio.Anexos;
using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Investimentos;
using Dominio.Lancamentos;

namespace Api.Features.Copias;

public sealed class LeitorCopia(EsquemaCopia esquema)
{
    private const int TamanhoMaximoDados = 200 * 1024 * 1024;

    public async Task<Copia> LerAsync(ZipArchive pacote, CancellationToken cancelamento)
    {
        var entrada = pacote.GetEntry(Copia.NomeDados) ?? throw Invalida();
        Copia copia;
        try
        {
            await using var dados = await ExtrairAsync(entrada, TamanhoMaximoDados, cancelamento);
            copia = await JsonSerializer.DeserializeAsync<Copia>(dados, esquema.Json, cancelamento) ?? throw Invalida();
        }
        catch (JsonException)
        {
            throw Invalida();
        }

        if (copia.Versao != Copia.VersaoAtual)
        {
            throw ErroAplicacao.Invalido("copia_de_outra_versao", "Este arquivo foi feito por outra versão do sistema");
        }

        Validar(copia);
        return copia;
    }

    public static async Task<(Stream Conteudo, string Tipo)> LerAnexoAsync(ZipArchive pacote, Guid id, CancellationToken cancelamento)
    {
        var conteudo = await ExtrairAsync(
            pacote.GetEntry(Copia.NomeAnexo(id)) ?? throw Invalida(), (int)Anexo.TamanhoMaximo, cancelamento);
        var inicio = conteudo.GetBuffer().AsSpan(0, (int)Math.Min(conteudo.Length, TipoArquivo.BytesNecessarios));
        return (conteudo, TipoArquivo.Detectar(inicio) ?? throw Invalida());
    }

    public static ErroAplicacao Invalida() =>
        ErroAplicacao.Invalido("copia_invalida", "Este arquivo não é uma cópia completa ou está danificado");

    private static async Task<MemoryStream> ExtrairAsync(ZipArchiveEntry entrada, int maximo, CancellationToken cancelamento)
    {
        var destino = new MemoryStream();
        await using var origem = await entrada.OpenAsync(cancelamento);
        var parte = new byte[81_920];
        int lidos;
        while ((lidos = await origem.ReadAsync(parte, cancelamento)) > 0)
        {
            if (destino.Length + lidos > maximo)
            {
                throw Invalida();
            }

            destino.Write(parte, 0, lidos);
        }

        destino.Position = 0;
        return destino;
    }

    private void Validar(Copia copia)
    {
        foreach (var lista in copia.Listas())
        {
            if (lista.Any(r => r is null || r.Id == Guid.Empty) || lista.DistinctBy(r => r.Id).Count() != lista.Count)
            {
                throw Invalida();
            }

            foreach (var registro in lista)
            {
                esquema.ExigirTamanhos(registro);
            }
        }

        copia.Contas.ForEach(c =>
        {
            c.Moeda = Conta.ValidarMoeda(c.Moeda);
            ValidadorLancamento.ExigirDatas(c.SaldoInicialData);
        });
        foreach (var cadastro in copia.Listas().SelectMany(l => l).OfType<Cadastro>())
        {
            cadastro.Nome = Cadastro.ValidarNome(cadastro.Nome);
        }

        copia.Contatos.ForEach(c => c.Documento = Documento.Normalizar(c.Documento));
        copia.Projetos.ForEach(p => Projeto.ValidarPeriodo(p.Inicio, p.Fim));
        copia.Metas.ForEach(m =>
        {
            m.DefinirAlvo(m.Tipo, m.CategoriaId, m.CentroId, m.ProjetoId);
            m.DefinirValor(m.ValorCentavos, m.Inicio, m.Fim);
        });
        copia.Transferencias.ForEach(t => t.Definir(t.ContaOrigemId, t.ContaDestinoId, t.Tipo, t.PercentualCentesimos, t.ValorCentavos));
        copia.Regras.ForEach(r => r.Definir(r.CategoriaId, r.CentroId, r.ProjetoId, r.ContatoId));
        copia.Cambios.ForEach(c =>
        {
            c.Definir(c.Moeda, c.Data, c.ValorEmTexto());
            ValidadorLancamento.ExigirDatas(c.Data);
        });
        ValidarInvestimentos(copia);
        copia.Cartoes.ForEach(c =>
        {
            c.DefinirCiclo(c.DiaVencimento, c.DiasFechamento);
            c.DefinirLimite(c.TipoLimite, c.LimiteCentavos);
            c.DefinirPessoas(c.Titular, c.Adicionais);
            ValidadorLancamento.ExigirDatas(c.PrimeiraFatura);
        });
        copia.Faturas.ForEach(f => ValidadorLancamento.ExigirDatas(f.Competencia, f.Fechamento, f.Vencimento));
        copia.Recorrencias.ForEach(ValidarSerie);
        ValidarLancamentos(copia);
    }

    private static void ValidarInvestimentos(Copia copia)
    {
        copia.Ativos.ForEach(a => a.Definir(a.Codigo, a.Classe, a.Moeda));
        var ativos = copia.Ativos.ToDictionary(a => a.Id);
        copia.Operacoes.ForEach(o =>
        {
            o.Definir(
                ativos.GetValueOrDefault(o.AtivoId) ?? throw Invalida(),
                o.Tipo,
                o.Data,
                Numero.Texto(o.Quantidade),
                o.ValorCentavos,
                o.CustosCentavos,
                o.ImpostoRetidoCentavos,
                Numero.Ler(Numero.Texto(o.Cambio)),
                o.Instituicao);
            ValidadorLancamento.ExigirDatas(o.Data);
        });
        copia.Cotacoes.ForEach(c => c.Valor = Numero.Ler(Numero.Texto(c.Valor)));
    }

    private static void ValidarSerie(Recorrencia serie)
    {
        Recorrencia.ValidarParcelas(serie.Tipo, serie.Parcelas);
        ValidadorLancamento.ExigirDatas(serie.Ancora, serie.AncoraCompetencia, serie.ProximaData);
        if (serie.Tipo == TipoRecorrencia.Fixa && !serie.Encerrada && serie.Modelo is null)
        {
            throw Invalida();
        }

        serie.Modelo = serie.Modelo?.Validar();
    }

    private static void ValidarLancamentos(Copia copia)
    {
        var itens = copia.Itens.OrderBy(i => i.Posicao).ToLookup(i => i.LancamentoId);
        foreach (var lancamento in copia.Lancamentos)
        {
            ValidadorLancamento.ExigirDatas(lancamento.DataPrevista, lancamento.DataEfetiva, lancamento.DataCompetencia);
            var sinal = lancamento.EstornoDeId is null ? 1 : -1;
            var modelos = itens[lancamento.Id].Select(i => i.ComoModelo()).ToList();
            new ModeloLancamento(
                lancamento.ContaId,
                lancamento.Descricao,
                modelos.ConvertAll(i => i with { ValorCentavos = sinal * i.ValorCentavos, ValorDestinoCentavos = sinal * i.ValorDestinoCentavos }),
                null,
                null,
                lancamento.Observacao,
                []).Validar();
            if (lancamento.ValorCentavos != modelos.Sum(i => i.ValorCentavos) || lancamento.DataEfetiva.HasValue != lancamento.ConfirmadoEm.HasValue)
            {
                throw Invalida();
            }
        }
    }
}
