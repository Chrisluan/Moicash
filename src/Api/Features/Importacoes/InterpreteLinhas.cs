using Dominio.Cadastros;
using Dominio.Comum;
using Dominio.Importacoes;
using Dominio.Lancamentos;

namespace Api.Features.Importacoes;

public sealed class InterpreteLinhas(
    List<Conta> contas,
    Conta? escolhida,
    bool inverter,
    DateOnly hoje,
    Dictionary<Guid, TipoCategoria> tipos,
    Dictionary<Guid, string> categorias,
    Dictionary<Guid, string> centros,
    Dictionary<Guid, string> projetos,
    Dictionary<Guid, string> contatos,
    Dictionary<Guid, string> tags,
    Func<Guid, bool> podeEscrever)
{
    private const string SemDescricao = "Sem descrição";

    private readonly Dictionary<Guid, string> moedas = contas.ToDictionary(c => c.Id, c => c.Moeda);
    private readonly Dictionary<Guid, string> nomesContas = contas.ToDictionary(c => c.Id, c => c.Nome);
    private readonly Dictionary<Guid, string> categoriasSimples = categorias.ToDictionary(c => c.Key, c => c.Value.Split('›')[^1]);

    public List<LinhaPrevia> Interpretar(List<LinhaLida> lidas)
    {
        var fitidsUnicos = lidas.Where(l => l.Fitid.Length > 0).GroupBy(l => l.Fitid).Where(g => g.Count() == 1).Select(g => g.Key).ToHashSet();
        var ocorrencias = new Dictionary<(Guid, DateOnly, long, string), int>();
        return lidas.ConvertAll(lida =>
        {
            var avisos = new List<string>();
            try
            {
                var linha = Interpretar(lida, avisos);
                if (fitidsUnicos.Contains(lida.Fitid))
                {
                    linha = linha with { Chave = Importacao.ChaveDoBanco(lida.Fitid) };
                }
                else
                {
                    var igual = (linha.ContaId, linha.DataPrevista, linha.Valor(), linha.Descricao.ToUpperInvariant());
                    ocorrencias[igual] = ocorrencias.GetValueOrDefault(igual) + 1;
                    linha = linha with
                    {
                        Chave = Importacao.ChaveDoConteudo(linha.DataPrevista, linha.Valor(), linha.Descricao, ocorrencias[igual]),
                    };
                }

                return new LinhaPrevia(lida.Numero, SituacaoImportacao.Nova, linha.DataReal(), linha.Descricao, linha.Valor(), avisos, linha, null);
            }
            catch (ErroAplicacao erro)
            {
                return new LinhaPrevia(
                    lida.Numero,
                    SituacaoImportacao.Invalida,
                    lida.Data,
                    Cortar(lida.Descricao, ModeloLancamento.TamanhoDescricao),
                    lida.Itens.Sum(i => i.ValorCentavos),
                    [erro.Message],
                    null,
                    null);
            }
        });
    }

    private static string Cortar(string texto, int tamanho) => texto.Length > tamanho ? texto[..tamanho].TrimEnd() : texto;

    private static ErroAplicacao Invalida(string mensagem) => ErroAplicacao.Invalido("linha_invalida", mensagem);

    private static Guid? Achar(Dictionary<Guid, string> nomes, string nome)
    {
        var procurado = Valores.Normalizar(nome);
        var achados = nomes.Where(n => Valores.Normalizar(n.Value) == procurado).Take(2).ToList();
        return achados.Count == 1 ? achados[0].Key : null;
    }

    private static Guid? Opcional(Dictionary<Guid, string> nomes, string nome, string rotulo, List<string> avisos)
    {
        if (nome.Length == 0)
        {
            return null;
        }

        var id = Achar(nomes, nome);
        if (id is null)
        {
            avisos.Add($"{rotulo} não encontrado: {nome}");
        }

        return id;
    }

    private static List<Guid> LerTags(Dictionary<Guid, string> nomes, string texto, List<string> avisos) =>
        texto.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(tag => Opcional(nomes, tag, "Tag", avisos))
            .OfType<Guid>()
            .ToList();

    private LinhaImportar Interpretar(LinhaLida lida, List<string> avisos)
    {
        var data = lida.Data ?? throw Invalida("Data ausente ou inválida");
        if (data.Year is < 1900 or > 2200)
        {
            throw Invalida("Data ausente ou inválida");
        }

        var conta = AcharConta(lida.Conta, avisos);
        var efetiva = lida.Efetiva ?? (lida.Realizada ? data : null);
        var linha = new LinhaImportar(
            lida.Numero,
            string.Empty,
            conta.Id,
            data,
            Cortar(lida.Descricao.Trim() is { Length: > 0 } descricao ? descricao : SemDescricao, ModeloLancamento.TamanhoDescricao),
            lida.Itens.ConvertAll(i => LerItem(i, lida.Exportada, avisos)),
            efetiva <= hoje ? efetiva : null,
            lida.Competencia,
            Opcional(contatos, lida.Contato, "Contato", avisos),
            LerTags(tags, lida.Tags, avisos),
            lida.Observacao.Length > 0 ? Cortar(lida.Observacao, ModeloLancamento.TamanhoObservacao) : null);
        linha.ComoModelo().Validar().ComDestinos(moedas);
        return linha;
    }

    private Conta AcharConta(string nome, List<string> avisos)
    {
        var conta = escolhida;
        if (nome.Length > 0)
        {
            if (Achar(nomesContas, nome) is { } id)
            {
                conta = contas.Find(c => c.Id == id);
            }
            else if (escolhida is not null)
            {
                avisos.Add($"Conta não encontrada: {nome}. Vai para {escolhida.Nome}");
            }
            else
            {
                throw Invalida($"Conta não encontrada: {nome}");
            }
        }

        return Exigir(conta ?? throw Invalida("Escolha a conta que vai receber os lançamentos"));
    }

    private Conta Exigir(Conta conta)
    {
        if (conta.Arquivada)
        {
            throw Invalida($"A conta {conta.Nome} está arquivada");
        }

        return podeEscrever(conta.Id) ? conta : throw Invalida($"Você não pode lançar na conta {conta.Nome}");
    }

    private ModeloItem LerItem(ItemLido item, bool exportada, List<string> avisos)
    {
        var valor = item.ValorCentavos ?? throw Invalida("Valor ausente ou inválido");
        if (valor == 0)
        {
            throw Invalida("Valor zerado");
        }

        var centro = Opcional(centros, item.Centro, "Centro", avisos);
        var projeto = Opcional(projetos, item.Projeto, "Projeto", avisos);
        if (item.Tipo == TipoItem.Transferencia)
        {
            if (exportada && valor > 0)
            {
                throw Invalida("Estorno de transferência não pode ser importado");
            }

            var destino = Achar(nomesContas, item.ContaDestino) ?? throw Invalida($"Conta de destino não encontrada: {item.ContaDestino}");
            Exigir(contas.Find(c => c.Id == destino)!);
            return new ModeloItem(TipoItem.Transferencia, -Math.Abs(valor), null, centro, projeto, destino, item.ValorDestinoCentavos);
        }

        valor = item.Tipo switch
        {
            null => inverter ? -valor : valor,
            _ when exportada => valor,
            TipoItem.Receita => Math.Abs(valor),
            _ => -Math.Abs(valor),
        };
        var tipo = valor > 0 ? TipoItem.Receita : TipoItem.Despesa;
        return new ModeloItem(tipo, valor, AcharCategoria(item.Categoria, tipo, avisos), centro, projeto);
    }

    private Guid? AcharCategoria(string nome, TipoItem tipo, List<string> avisos)
    {
        if (nome.Length == 0)
        {
            return null;
        }

        var esperado = tipo == TipoItem.Receita ? TipoCategoria.Receita : TipoCategoria.Despesa;
        var doTipo = (Dictionary<Guid, string> nomes) => nomes.Where(c => tipos[c.Key] == esperado).ToDictionary();
        var id = Achar(doTipo(categorias), nome) ?? Achar(doTipo(categoriasSimples), nome);
        if (id is null)
        {
            avisos.Add($"Categoria não encontrada: {nome}");
        }

        return id;
    }
}
