using Api.Infra.Planilhas;
using Dominio.Comum;
using Dominio.Lancamentos;

namespace Api.Features.Importacoes;

public static class LeitorPlanilha
{
    private const int LinhasDoCabecalho = 50;

    private static readonly Dictionary<string, Campo> Nomes = new (Campo Campo, string Nomes)[]
    {
        (Campo.Numero, "numero do lancamento"),
        (Campo.Data, "data|date|data lancamento|data do lancamento|data movimento|data mov|data da compra|data compra|data da transacao|data transacao|dt"),
        (Campo.Vencimento, "vencimento|data de vencimento|data vencimento|data prevista"),
        (Campo.Efetivacao, "efetivacao|data de pagamento|data pagamento|data efetiva"),
        (Campo.Competencia, "competencia|data de competencia|data competencia"),
        (Campo.Descricao, "descricao|historico|lancamento|title|titulo|description|estabelecimento|memo|detalhes"),
        (Campo.Valor, "valor|valor r|valor em r|valor brl|amount|value|quantia"),
        (Campo.Credito, "credito|creditos|credito r|entrada|entradas|entrada r|entradas r"),
        (Campo.Debito, "debito|debitos|debito r|saida|saidas|saida r|saidas r"),
        (Campo.Conta, "conta|account"),
        (Campo.Destino, "conta de destino|conta destino"),
        (Campo.ValorDestino, "valor de destino"),
        (Campo.Tipo, "tipo|type|tipo de lancamento"),
        (Campo.Categoria, "categoria|category"),
        (Campo.Centro, "centro|centro de custo"),
        (Campo.Projeto, "projeto"),
        (Campo.Contato, "contato|fornecedor|cliente|favorecido"),
        (Campo.Tags, "tags|etiquetas"),
        (Campo.Observacao, "observacao|observacoes|notas"),
    }.SelectMany(par => par.Nomes.Split('|').Select(nome => KeyValuePair.Create(nome, par.Campo))).ToDictionary();

    private enum Campo
    {
        Numero,
        Data,
        Vencimento,
        Efetivacao,
        Competencia,
        Descricao,
        Valor,
        Credito,
        Debito,
        Conta,
        Destino,
        ValorDestino,
        Tipo,
        Categoria,
        Centro,
        Projeto,
        Contato,
        Tags,
        Observacao,
    }

    public static List<LinhaLida> LerTexto(string texto)
    {
        foreach (var separador in ";,\t|")
        {
            var linhas = LeitorCsv.Ler(texto, separador);
            if (AcharCabecalho(linhas) is { } cabecalho)
            {
                return Ler(linhas, cabecalho);
            }
        }

        throw SemCabecalho();
    }

    public static List<LinhaLida> Ler(List<List<Celula>> linhas) => Ler(linhas, AcharCabecalho(linhas) ?? throw SemCabecalho());

    private static ErroAplicacao SemCabecalho() =>
        ErroAplicacao.Invalido("colunas_ausentes", "Não encontrei as colunas. O arquivo precisa de um cabeçalho com Data, Descrição e Valor");

    private static Cabecalho? AcharCabecalho(List<List<Celula>> linhas)
    {
        for (var i = 0; i < Math.Min(linhas.Count, LinhasDoCabecalho); i++)
        {
            var colunas = new Dictionary<Campo, int>();
            for (var coluna = 0; coluna < linhas[i].Count; coluna++)
            {
                if (Nomes.TryGetValue(Valores.Normalizar(linhas[i][coluna].Texto), out var campo))
                {
                    colunas.TryAdd(campo, coluna);
                }
            }

            if (colunas.ContainsKey(Campo.Descricao)
                && (colunas.ContainsKey(Campo.Valor) || colunas.ContainsKey(Campo.Credito) || colunas.ContainsKey(Campo.Debito))
                && (colunas.ContainsKey(Campo.Data) || colunas.ContainsKey(Campo.Vencimento) || colunas.ContainsKey(Campo.Efetivacao)))
            {
                return new Cabecalho(i, colunas);
            }
        }

        return null;
    }

    private static List<LinhaLida> Ler(List<List<Celula>> linhas, Cabecalho cabecalho)
    {
        var colunas = cabecalho.Colunas;
        var corpo = linhas.Skip(cabecalho.Linha + 1).ToList();
        Campo[] datas = [Campo.Data, Campo.Vencimento, Campo.Efetivacao, Campo.Competencia];
        var mesPrimeiro = Valores.UsaMesPrimeiro(corpo.SelectMany(l => datas.Select(d => Celula(l, d)).Where(c => c.Numero is null).Select(c => c.Texto)));
        var lidas = new List<LinhaLida>();
        var porNumero = new Dictionary<string, LinhaLida>();
        for (var i = 0; i < corpo.Count; i++)
        {
            var linha = corpo[i];
            var efetiva = Data(Campo.Efetivacao);
            var data = Data(Campo.Vencimento) ?? Data(Campo.Data) ?? efetiva;
            var valor = LerValor(linha);
            if (data is null && valor is null)
            {
                continue;
            }

            var item = new ItemLido(
                valor,
                LerTipo(Texto(Campo.Tipo)),
                Texto(Campo.Categoria),
                Texto(Campo.Centro),
                Texto(Campo.Projeto),
                Texto(Campo.Destino),
                Valores.Centavos(Celula(linha, Campo.ValorDestino)));
            var numero = Texto(Campo.Numero);
            if (numero.Length > 0 && porNumero.TryGetValue(numero, out var iniciada))
            {
                iniciada.Itens.Add(item);
                continue;
            }

            var lida = new LinhaLida(cabecalho.Linha + i + 2, data, Texto(Campo.Descricao), [item])
            {
                Realizada = !colunas.ContainsKey(Campo.Efetivacao) && !colunas.ContainsKey(Campo.Vencimento),
                Efetiva = efetiva,
                Competencia = Data(Campo.Competencia),
                Conta = Texto(Campo.Conta),
                Contato = Texto(Campo.Contato),
                Tags = Texto(Campo.Tags),
                Observacao = Texto(Campo.Observacao),
                Exportada = numero.Length > 0,
            };
            lidas.Add(lida);
            if (numero.Length > 0)
            {
                porNumero.Add(numero, lida);
            }

            string Texto(Campo campo) => Celula(linha, campo).Texto.Trim();

            DateOnly? Data(Campo campo) => Valores.Data(Celula(linha, campo), mesPrimeiro);
        }

        return lidas;

        Celula Celula(List<Celula> linha, Campo campo) =>
            colunas.TryGetValue(campo, out var coluna) && coluna < linha.Count ? linha[coluna] : new Celula(string.Empty);

        long? LerValor(List<Celula> linha)
        {
            if (Valores.Centavos(Celula(linha, Campo.Valor)) is { } valor)
            {
                return valor;
            }

            var credito = Valores.Centavos(Celula(linha, Campo.Credito));
            var debito = Valores.Centavos(Celula(linha, Campo.Debito));
            return credito is null && debito is null ? null : Math.Abs(credito ?? 0) - Math.Abs(debito ?? 0);
        }
    }

    private static TipoItem? LerTipo(string texto) => Valores.Normalizar(texto) switch
    {
        "receita" or "credito" or "entrada" or "c" => TipoItem.Receita,
        "despesa" or "debito" or "saida" or "d" => TipoItem.Despesa,
        "transferencia" => TipoItem.Transferencia,
        _ => null,
    };

    private sealed record Cabecalho(int Linha, Dictionary<Campo, int> Colunas);
}
