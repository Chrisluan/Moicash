using System.Globalization;
using System.Text.RegularExpressions;
using Api.Features.Importacoes;
using Api.Infra.Planilhas;
using Dominio.Comum;
using Dominio.Investimentos;

namespace Api.Features.Investimentos;

public sealed record NegocioLido(
    DateOnly Data,
    string Titulo,
    TipoOperacao Tipo,
    decimal Quantidade,
    long ValorCentavos,
    long CustosCentavos,
    long ImpostoRetidoCentavos,
    string? Instituicao,
    decimal? Cambio = null);

public static partial class LeitorNota
{
    public static readonly IReadOnlyList<string> Colunas =
        ["Data", "Código", "Tipo", "Quantidade", "Valor", "Custos", "Imposto retido", "Câmbio", "Instituição"];

    private const int MaximoLinhas = 5_000;
    private const int LinhasDoCabecalho = 50;

    private static readonly Dictionary<TipoOperacao, string> Tipos = new()
    {
        [TipoOperacao.Compra] = "Compra",
        [TipoOperacao.Venda] = "Venda",
        [TipoOperacao.Dividendo] = "Dividendo",
        [TipoOperacao.Jcp] = "JCP",
        [TipoOperacao.Rendimento] = "Rendimento",
        [TipoOperacao.Desdobramento] = "Desdobramento",
        [TipoOperacao.Bonificacao] = "Bonificação",
        [TipoOperacao.Vencimento] = "Vencimento",
        [TipoOperacao.Exercicio] = "Exercício",
    };

    private static readonly Dictionary<string, TipoOperacao> PorNome = Tipos
        .Select(t => KeyValuePair.Create(Valores.Normalizar(t.Value), t.Key))
        .Append(KeyValuePair.Create("c", TipoOperacao.Compra))
        .Append(KeyValuePair.Create("v", TipoOperacao.Venda))
        .Append(KeyValuePair.Create("juros sobre capital proprio", TipoOperacao.Jcp))
        .ToDictionary();

    private static readonly Dictionary<string, int> Cabecalhos = new (int Coluna, string Nomes)[]
    {
        (0, "data|data do negocio|data pregao"),
        (1, "codigo|codigo de negociacao|ativo|papel|produto"),
        (2, "tipo|tipo de movimentacao|operacao|c v"),
        (3, "quantidade|qtd|qtde"),
        (4, "valor|valor total|valor da operacao"),
        (5, "custos|taxas"),
        (6, "imposto retido|irrf|ir"),
        (7, "cambio"),
        (8, "instituicao|corretora"),
    }.SelectMany(par => par.Nomes.Split('|').Select(nome => KeyValuePair.Create(nome, par.Coluna))).ToDictionary();

    public static string NomeDe(TipoOperacao tipo) => Tipos[tipo];

    public static List<NegocioLido> Ler(byte[] conteudo)
    {
        var lidos = LeitorPdf.EhPdf(conteudo) ? LerNota(LeitorPdf.Linhas(conteudo)) : LerPlanilha(LeitorArquivo.LerCelulas(conteudo, MaximoLinhas));
        return lidos.Count > 0
            ? lidos
            : throw ErroAplicacao.Invalido("arquivo_vazio", "Não encontrei operações neste arquivo. Use a nota em PDF da corretora ou a planilha modelo");
    }

    public static List<NegocioLido> LerNota(IReadOnlyList<string> linhas)
    {
        var lidos = new List<NegocioLido>();
        var inicial = linhas.SelectMany(l => DataCompleta().Matches(l)).Select(m => Valores.Data(m.Value)).FirstOrDefault(d => d is not null);
        var (data, nota) = (inicial, new List<NegocioLido>());
        var (custos, retido) = (0L, 0L);
        foreach (var linha in linhas)
        {
            if (CabecalhoNota().Match(linha) is { Success: true } cabecalho && Valores.Data(cabecalho.Groups["data"].Value) is { } outra)
            {
                Fechar();
                data = outra;
            }
            else if (LinhaNegocio().Match(linha) is { Success: true } negocio && data is { } dia)
            {
                nota.Add(new NegocioLido(
                    dia,
                    negocio.Groups["titulo"].Value.Trim(),
                    negocio.Groups["lado"].Value == "C" ? TipoOperacao.Compra : TipoOperacao.Venda,
                    LerDecimal(new Celula(negocio.Groups["quantidade"].Value)) ?? 0,
                    Valores.Centavos(negocio.Groups["valor"].Value) ?? 0,
                    0,
                    0,
                    null));
            }

            custos += Custo().Matches(linha).Sum(m => Valores.Centavos(m.Groups["valor"].Value) ?? 0);
            retido += Retido().Matches(linha).Sum(m => Valores.Centavos(m.Groups["valor"].Value) ?? 0);
        }

        Fechar();
        return lidos;

        void Fechar()
        {
            var comCustos = Ratear(nota, custos, _ => true, (n, valor) => n with { CustosCentavos = valor });
            lidos.AddRange(Ratear(comCustos, retido, n => n.Tipo == TipoOperacao.Venda, (n, valor) => n with { ImpostoRetidoCentavos = valor }));
            (nota, custos, retido) = ([], 0, 0);
        }
    }

    public static List<NegocioLido> LerPlanilha(List<List<Celula>> linhas)
    {
        for (var i = 0; i < Math.Min(linhas.Count, LinhasDoCabecalho); i++)
        {
            var colunas = new Dictionary<int, int>();
            for (var coluna = 0; coluna < linhas[i].Count; coluna++)
            {
                if (Cabecalhos.TryGetValue(Valores.Normalizar(linhas[i][coluna].Texto), out var campo))
                {
                    colunas.TryAdd(campo, coluna);
                }
            }

            if (Enumerable.Range(0, 5).All(colunas.ContainsKey))
            {
                return linhas.Skip(i + 1).Select(l => LerLinha(l, colunas)).OfType<NegocioLido>().ToList();
            }
        }

        throw ErroAplicacao.Invalido("colunas_ausentes", "A planilha precisa das colunas Data, Código, Tipo, Quantidade e Valor");
    }

    private static NegocioLido? LerLinha(List<Celula> linha, Dictionary<int, int> colunas)
    {
        if (Valores.Data(Celula(0), false) is not { } data
            || !PorNome.TryGetValue(Valores.Normalizar(Celula(2).Texto), out var tipo)
            || Celula(1).Vazia)
        {
            return null;
        }

        var instituicao = Celula(8).Texto.Trim();
        return new NegocioLido(
            data,
            Celula(1).Texto.Trim(),
            tipo,
            LerDecimal(Celula(3)) ?? 0,
            Math.Abs(Valores.Centavos(Celula(4)) ?? 0),
            Math.Abs(Valores.Centavos(Celula(5)) ?? 0),
            Math.Abs(Valores.Centavos(Celula(6)) ?? 0),
            instituicao.Length == 0 ? null : instituicao[..Math.Min(instituicao.Length, Operacao.TamanhoInstituicao)],
            LerDecimal(Celula(7)));

        Celula Celula(int campo) => colunas.TryGetValue(campo, out var coluna) && coluna < linha.Count ? linha[coluna] : new Celula(string.Empty);
    }

    private static decimal? LerDecimal(Celula celula)
    {
        if (celula.Numero is { } numero)
        {
            return Numero.Limitar(numero);
        }

        var texto = celula.Texto.Trim().Replace(".", string.Empty, StringComparison.Ordinal).Replace(',', '.');
        return decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor) ? Numero.Limitar(valor) : null;
    }

    private static List<NegocioLido> Ratear(
        List<NegocioLido> negocios,
        long total,
        Func<NegocioLido, bool> participa,
        Func<NegocioLido, long, NegocioLido> aplicar)
    {
        var restanteValor = negocios.Where(participa).Sum(n => n.ValorCentavos);
        var restante = total;
        return negocios.ConvertAll(n =>
        {
            if (!participa(n) || restanteValor == 0)
            {
                return n;
            }

            var parte = Numero.Centavos((decimal)restante * n.ValorCentavos / restanteValor);
            (restante, restanteValor) = (restante - parte, restanteValor - n.ValorCentavos);
            return aplicar(n, parte);
        });
    }

    [GeneratedRegex(@"\b\d{2}/\d{2}/\d{4}\b", RegexOptions.None, 1000)]
    private static partial Regex DataCompleta();

    [GeneratedRegex(@"^\d[\d.]*\s+\d+\s+(?<data>\d{2}/\d{2}/\d{4})$", RegexOptions.None, 1000)]
    private static partial Regex CabecalhoNota();

    [GeneratedRegex(
        @"^(?:\d\s?-\s?)?(?:BOVESPA|B3\b[^\d]*?)\s*(?<lado>[CV])\s+(?:VISTA|FRACION[ÁA]RIO|OP[ÇC][ÃA]O DE COMPRA|OP[ÇC][ÃA]O DE VENDA|LEIL[ÃA]O)\s+(?:\d{2}/\d{2}\s+)?(?<titulo>.+?)\s+(?<quantidade>\d[\d.]*)\s+\d[\d.]*,\d{2,}\s+(?<valor>\d[\d.]*,\d{2})\s*[CD]?$",
        RegexOptions.None,
        1000)]
    private static partial Regex LinhaNegocio();

    [GeneratedRegex(
        @"(?:Taxa de liquida[çc][ãa]o|Taxa de Registro|Taxa de termo/op[çc][õo]es|Taxa A\.?N\.?A\.?|Emolumentos|Taxa Operacional|Corretagem|Execu[çc][ãa]o(?: Casa)?|Taxa de Cust[óo]dia|I\.?S\.?S\.?(?: \([^)]*\))?|Impostos|Outros|Outras)\s+(?<valor>\d[\d.]*,\d{2})",
        RegexOptions.IgnoreCase,
        1000)]
    private static partial Regex Custo();

    [GeneratedRegex(@"I\.?R\.?R\.?F\.?\s+s/\s*opera[^\d]*\d[\d.]*,\d{2}\s+(?<valor>\d[\d.]*,\d{2})", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex Retido();
}
