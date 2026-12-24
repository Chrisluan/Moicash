using Api.Features.Importacoes;
using Api.Infra.Seguranca;
using Dados;
using Dominio.Acesso;
using Dominio.Investimentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Investimentos;

public sealed record LinhaNota(
    int Linha,
    string Titulo,
    Guid? AtivoId,
    TipoOperacao Tipo,
    DateOnly Data,
    string Quantidade,
    long ValorCentavos,
    long CustosCentavos,
    long ImpostoRetidoCentavos,
    string? Cambio,
    string? Instituicao,
    bool JaExiste);

public sealed record PreviaNota(IReadOnlyList<LinhaNota> Linhas);

public sealed class ServicoNota(FinancasContexto contexto, SessaoAtual sessao)
{
    public async Task<PreviaNota> LerAsync(IFormFile arquivo, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Investimentos, NivelAcesso.Escrita);
        var lidos = LeitorNota.Ler(await LeitorArquivo.ConteudoAsync(arquivo, cancelamento));
        var ativos = await contexto.Ativos.AsNoTracking().ToListAsync(cancelamento);
        var porTitulo = new Dictionary<string, Guid>();
        foreach (var ativo in ativos)
        {
            porTitulo.TryAdd(Valores.Normalizar(ativo.Nome), ativo.Id);
            porTitulo.TryAdd(Valores.Normalizar(ativo.Codigo ?? string.Empty), ativo.Id);
        }

        porTitulo.Remove(string.Empty);
        var datas = lidos.Select(l => l.Data).ToHashSet();
        var existentes = (await contexto.Operacoes.AsNoTracking().Where(o => datas.Contains(o.Data)).ToListAsync(cancelamento))
            .Select(o => (o.AtivoId, o.Data, o.Tipo, o.Quantidade, o.ValorCentavos))
            .ToHashSet();
        return new PreviaNota(lidos.Select((lido, indice) =>
        {
            var ativoId = Achar(lido.Titulo, porTitulo);
            return new LinhaNota(
                indice + 1,
                lido.Titulo,
                ativoId,
                lido.Tipo,
                lido.Data,
                Numero.Texto(lido.Quantidade),
                lido.ValorCentavos,
                lido.CustosCentavos,
                lido.ImpostoRetidoCentavos,
                lido.Cambio is { } cambio ? Numero.Texto(cambio) : null,
                lido.Instituicao,
                ativoId is { } id && existentes.Contains((id, lido.Data, lido.Tipo, lido.Quantidade, lido.ValorCentavos)));
        }).ToList());
    }

    private static Guid? Achar(string titulo, Dictionary<string, Guid> porTitulo)
    {
        var limpo = Valores.Normalizar(titulo);
        if (porTitulo.TryGetValue(limpo, out var exato))
        {
            return exato;
        }

        foreach (var palavra in limpo.Split(' '))
        {
            if (porTitulo.TryGetValue(palavra, out var porCodigo))
            {
                return porCodigo;
            }
        }

        return null;
    }
}
