using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Api.Tests;

public sealed class CopiasTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private static readonly DateOnly Hoje = Lancar.Hoje;
    private static readonly DateOnly Mes = new(Hoje.Year, Hoje.Month, 1);
    private static readonly string[] Recursos = ["contas", "categorias", "centros", "projetos", "contatos", "tags", "cartoes", "metas", "transferencias", "regras"];

    [Fact]
    public async Task CopiaCompletaVaiParaOutroEspacoSemPerderNada()
    {
        var origem = await CheioAsync();
        var arquivo = await BaixarAsync(origem);
        var destino = await servidor.NovoCliente().CadastrarAsync();
        var resultado = await RestaurarAsync(destino, arquivo);
        var todos = await origem.TodosAsync();
        Assert.Equal((todos.Count, 1, 0), (Numero(resultado, "lancamentos"), Numero(resultado, "anexos"), Numero(resultado, "jaExistiam")));

        await CompararAsync(origem, destino);
        var comAnexo = (await destino.TodosAsync()).Single(l => l.GetProperty("anexos").GetArrayLength() > 0);
        var anexo = comAnexo.GetProperty("anexos")[0].GetProperty("id").GetGuid();
        Assert.Equal(Arquivos.Pdf, await destino.Http.GetByteArrayAsync($"/api/anexos/{anexo}"));
        Assert.Equal(3, (await destino.LerAsync("/api/preferencias")).GetProperty("antecedenciaDias").GetInt32());

        foreach (var cliente in new[] { destino, origem })
        {
            var repetida = await RestaurarAsync(cliente, arquivo);
            Assert.Equal((0, 0, 0, todos.Count), (Numero(repetida, "lancamentos"), Numero(repetida, "cadastros"), Numero(repetida, "recorrencias"), Numero(repetida, "jaExistiam")));
        }

        await CompararAsync(origem, destino);
        await CompararAsync(destino, origem);
    }

    [Fact]
    public async Task CopiaDoMesLevaSaldoAnteriorEAsProximasRepeticoes()
    {
        var origem = await servidor.NovoCliente().CadastrarAsync();
        var banco = await origem.CriarContaAsync("Banco", 1_000);
        var inter = await origem.CriarContaAsync("Inter");
        var antes = Mes.AddDays(-10);
        await origem.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(5_000), antes, antes));
        await origem.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Para(inter, -700), antes, antes));
        await origem.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-90), antes));
        await origem.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(300), Mes, Mes));
        await origem.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-9), Mes.AddMonths(1)));
        await origem.CriarAsync("lancamentos", Lancar.Dados(
            banco, Lancar.Item(-400), Mes.AddMonths(-1), recorrencia: new { tipo = "parcelada", frequencia = "mensal", parcelas = 4 }, descricao: "Parcela"));
        await origem.CriarAsync("lancamentos", Lancar.Dados(
            banco, Lancar.Item(-50), Mes, recorrencia: new { tipo = "fixa", frequencia = "mensal" }, descricao: "Aluguel"));

        var destino = await servidor.NovoCliente().CadastrarAsync();
        var arquivo = await BaixarAsync(origem, Mes, Mes.AddMonths(1).AddDays(-1));
        await RestaurarAsync(destino, arquivo);
        Assert.Equal((await origem.SaldoAsync(banco)).Confirmado, (await destino.SaldoAsync(banco)).Confirmado);
        Assert.Equal((700, 700), await destino.SaldoAsync(inter));
        var copiados = await destino.TodosAsync();
        Assert.Equal(3, copiados.Count(l => l.Texto("descricao") == "Parcela"));
        Assert.True(copiados.Count(l => l.Texto("descricao") == "Aluguel") >= 24);
        Assert.Equal(1, copiados.Count(l => l.Texto("descricao") == "Teste"));

        var resultado = await RestaurarAsync(destino, await BaixarAsync(origem, Mes.AddMonths(1), Mes.AddMonths(2).AddDays(-1)));
        Assert.Equal(1, Numero(resultado, "lancamentos"));
    }

    [Fact]
    public async Task CadastrosComMesmoNomeSaoAproveitados()
    {
        var origem = await servidor.NovoCliente().CadastrarAsync();
        var banco = await origem.CriarContaAsync("Banco");
        var casa = Cliente.Id(await origem.CriarAsync("categorias", new { nome = "Casa", tipo = "despesa" }));
        var luz = Cliente.Id(await origem.CriarAsync("categorias", new { nome = "Luz", tipo = "despesa", paiId = casa }));
        await origem.CriarAsync("lancamentos", Lancar.Dados(
            banco, Lancar.Item(-50, luz), Hoje, recorrencia: new { tipo = "fixa", frequencia = "mensal" }));
        var destino = await servidor.NovoCliente().CadastrarAsync();
        var bancoDaqui = await destino.CriarContaAsync("BANCO");
        var casaDaqui = Cliente.Id(await destino.CriarAsync("categorias", new { nome = "casa", tipo = "despesa" }));

        var arquivo = await BaixarAsync(origem);
        await RestaurarAsync(destino, arquivo);
        Assert.Single((await destino.LerAsync("/api/contas")).GetProperty("itens").EnumerateArray());
        var categorias = (await destino.LerAsync("/api/categorias")).GetProperty("itens").EnumerateArray().ToList();
        Assert.Equal(2, categorias.Count);
        Assert.Equal(casaDaqui, categorias.Single(c => c.Texto("nome") == "Luz").GetProperty("paiId").GetGuid());
        var lancamentos = await destino.TodosAsync();
        Assert.All(lancamentos, l => Assert.Equal(bancoDaqui, l.GetProperty("contaId").GetGuid()));

        var primeiro = lancamentos.MinBy(l => l.Data());
        await Cliente.ExigirAsync(
            await destino.EnviarAsync(HttpMethod.Delete, $"/api/lancamentos/{Cliente.Id(primeiro)}?escopo=este", Cliente.Rev(primeiro)), HttpStatusCode.NoContent);
        Assert.Equal(1, Numero(await RestaurarAsync(destino, arquivo), "lancamentos"));
        Assert.Equal(0, Numero(await RestaurarAsync(destino, arquivo), "lancamentos"));
        Assert.Equal(lancamentos.Count, (await destino.TodosAsync()).Count);

        var incompativel = await servidor.NovoCliente().CadastrarAsync();
        await incompativel.CriarContaAsync("Banco", moeda: "USD");
        await Cliente.ExigirAsync(await EnviarAsync(incompativel, arquivo), HttpStatusCode.Conflict, "conta_incompativel");
        Assert.Empty(await incompativel.TodosAsync());
    }

    [Fact]
    public async Task ArquivoInvalidoNaoGravaNada()
    {
        var origem = await CheioAsync();
        var arquivo = await BaixarAsync(origem);
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        await Cliente.ExigirAsync(await EnviarAsync(cliente, Arquivos.Pdf), HttpStatusCode.BadRequest, "copia_invalida");
        foreach (var (mudar, codigo) in new (Action<JsonNode>, string)[]
        {
            (d => d["versao"] = 99, "copia_de_outra_versao"),
            (d => d["contas"] = null, "copia_invalida"),
            (d => d["contas"]!.AsArray().Clear(), "copia_invalida"),
            (d => d["itens"]![0]!["valorCentavos"] = 0, "valor_invalido"),
            (d => d["itens"]!.AsArray().Clear(), "itens_invalidos"),
            (d => d["contas"]![0]!["nome"] = new string('x', 500), "copia_invalida"),
            (d => d["contas"]![0]!["tipo"] = "qualquer", "copia_invalida"),
        })
        {
            await Cliente.ExigirAsync(await EnviarAsync(cliente, Mudar(arquivo, mudar)), HttpStatusCode.BadRequest, codigo);
        }

        await Cliente.ExigirAsync(await EnviarAsync(cliente, Mudar(arquivo, _ => { }, false)), HttpStatusCode.BadRequest, "copia_invalida");
        Assert.Empty(await cliente.TodosAsync());
        Assert.Empty((await cliente.LerAsync("/api/contas")).GetProperty("itens").EnumerateArray());
        await Cliente.ExigirAsync(await cliente.Http.GetAsync($"/api/copia?de={Hoje:yyyy-MM-dd}"), HttpStatusCode.BadRequest, "periodo_invalido");
    }

    [Fact]
    public async Task SoAdministradorCopiaESomenteOProprioEspaco()
    {
        var dono = await CheioAsync();
        var arquivo = await BaixarAsync(dono);
        var texto = Dados(arquivo).ToJsonString();
        foreach (var interno in new[] { "tenantId", "criadoPor", "senha", dono.Email })
        {
            Assert.DoesNotContain(interno, texto, StringComparison.OrdinalIgnoreCase);
        }

        var editor = await dono.ConvidarAsync(await servidor.NovoCliente().CadastrarAsync(), "editor");
        await Cliente.ExigirAsync(await editor.Http.GetAsync("/api/copia"), HttpStatusCode.Forbidden);
        await Cliente.ExigirAsync(await EnviarAsync(editor, arquivo), HttpStatusCode.Forbidden);

        var intruso = await servidor.NovoCliente().CadastrarAsync();
        var vazio = Dados(await BaixarAsync(intruso));
        Assert.All(vazio.AsObject().Where(p => p.Value is JsonArray), p => Assert.Empty(p.Value!.AsArray()));
        var antes = (await dono.TodosAsync()).ConvertAll(l => l.GetRawText());
        await RestaurarAsync(intruso, arquivo);
        Assert.Equal(antes, (await dono.TodosAsync()).ConvertAll(l => l.GetRawText()));
    }

    private static async Task CompararAsync(Cliente origem, Cliente destino)
    {
        foreach (var recurso in Recursos)
        {
            Assert.Equal(await SemRevAsync(origem, $"/api/{recurso}?limite=200"), await SemRevAsync(destino, $"/api/{recurso}?limite=200"));
        }

        Assert.Equal(Normalizar(await origem.TodosAsync()), Normalizar(await destino.TodosAsync()));
        var periodo = $"de={Mes.AddMonths(-2):yyyy-MM-dd}&ate={Mes.AddMonths(3).AddDays(-1):yyyy-MM-dd}";
        foreach (var rota in new[]
        {
            "/api/contas/saldos",
            $"/api/contas/saldos?ate={Mes.AddMonths(6):yyyy-MM-dd}",
            $"/api/cartoes/faturas?{periodo}",
            $"/api/metas/acompanhamento?{periodo}",
            $"/api/transferencias/acompanhamento?{periodo}",
        })
        {
            Assert.Equal(await SemRevAsync(origem, rota), await SemRevAsync(destino, rota));
        }
    }

    private static async Task<string> SemRevAsync(Cliente cliente, string rota) => Limpar(JsonNode.Parse(await cliente.Http.GetStringAsync(rota))!);

    private static List<string> Normalizar(List<JsonElement> lancamentos) =>
        lancamentos.ConvertAll(l => Limpar(JsonNode.Parse(l.GetRawText())!)).Order(StringComparer.Ordinal).ToList();

    private static string Limpar(JsonNode no)
    {
        Percorrer(no);
        return no.ToJsonString();

        static void Percorrer(JsonNode? atual)
        {
            if (atual is JsonObject objeto)
            {
                objeto.Remove("rev");
                if (objeto["anexos"] is JsonArray anexos)
                {
                    anexos.ToList().ForEach(a => a!.AsObject().Remove("id"));
                }

                objeto.Select(p => p.Value).ToList().ForEach(Percorrer);
            }
            else if (atual is JsonArray lista)
            {
                lista.ToList().ForEach(Percorrer);
            }
        }
    }

    private static int Numero(JsonElement resultado, string campo) => resultado.GetProperty(campo).GetInt32();

    private static async Task<byte[]> BaixarAsync(Cliente cliente, DateOnly? de = null, DateOnly? ate = null)
    {
        var resposta = await cliente.Http.GetAsync(de is null ? "/api/copia" : $"/api/copia?de={de:yyyy-MM-dd}&ate={ate:yyyy-MM-dd}");
        await Cliente.ExigirAsync(resposta, HttpStatusCode.OK);
        return await resposta.Content.ReadAsByteArrayAsync();
    }

    private static Task<HttpResponseMessage> EnviarAsync(Cliente cliente, byte[] arquivo) =>
        cliente.Http.PostAsync("/api/copia", new MultipartFormDataContent { { new ByteArrayContent(arquivo), "arquivo", "moicash.zip" } });

    private static async Task<JsonElement> RestaurarAsync(Cliente cliente, byte[] arquivo)
    {
        var resposta = await EnviarAsync(cliente, arquivo);
        await Cliente.ExigirAsync(resposta, HttpStatusCode.OK);
        return await Cliente.CorpoAsync(resposta);
    }

    private static JsonNode Dados(byte[] arquivo)
    {
        using var pacote = new ZipArchive(new MemoryStream(arquivo));
        using var dados = pacote.GetEntry("dados.json")!.Open();
        return JsonNode.Parse(dados)!;
    }

    private static byte[] Mudar(byte[] arquivo, Action<JsonNode> mudar, bool comAnexos = true)
    {
        var dados = Dados(arquivo);
        mudar(dados);
        var memoria = new MemoryStream();
        memoria.Write(arquivo);
        using (var pacote = new ZipArchive(memoria, ZipArchiveMode.Update, true))
        {
            foreach (var entrada in pacote.Entries.Where(e => e.FullName == "dados.json" || !comAnexos).ToList())
            {
                entrada.Delete();
            }

            using var destino = pacote.CreateEntry("dados.json").Open();
            destino.Write(Encoding.UTF8.GetBytes(dados.ToJsonString()));
        }

        return memoria.ToArray();
    }

    private async Task<Cliente> CheioAsync()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var banco = await cliente.CriarContaAsync("Banco", 10_000);
        var inter = await cliente.CriarContaAsync("Inter");
        var dolar = await cliente.CriarContaAsync("Dólar", 500, "USD");
        var casa = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "Casa", tipo = "despesa" }));
        var luz = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "Luz", tipo = "despesa", paiId = casa }));
        var centro = Cliente.Id(await cliente.CriarAsync("centros", new { nome = "Obra", tipo = "custo" }));
        var projeto = Cliente.Id(await cliente.CriarAsync("projetos", new { nome = "Viagem" }));
        var contato = Cliente.Id(await cliente.CriarAsync("contatos", new { nome = "Ana", tipo = "cliente", documento = "52998224725" }));
        var tag = Cliente.Id(await cliente.CriarTagAsync("Urgente"));
        var cartao = Cliente.Id(await cliente.CriarAsync("cartoes", new
        {
            nome = "Visa", diaVencimento = 10, diasFechamento = 7, tipoLimite = "total", limiteCentavos = 90_000, contaPagamentoId = banco, adicionais = new[] { "Bia" },
        }));
        await cliente.CriarAsync("metas", new { nome = "Teto", tipo = "categoria", categoriaId = casa, valorCentavos = 5_000, inicio = Mes });
        var regra = Cliente.Id(await cliente.CriarAsync(
            "transferencias", new { nome = "Reserva", contaOrigemId = banco, contaDestinoId = inter, tipo = "percentual", percentualCentesimos = 1_000 }));
        var completo = await cliente.CriarAsync("lancamentos", new
        {
            contaId = banco,
            descricao = "Completo",
            dataPrevista = Hoje,
            dataEfetiva = Hoje,
            contatoId = contato,
            formaPagamento = "pix",
            observacao = "Nota",
            tagIds = new[] { tag },
            itens = new object[]
            {
                new { tipo = "despesa", valorCentavos = -300, categoriaId = luz, centroId = centro, projetoId = projeto },
                new { tipo = "receita", valorCentavos = 2_000 },
            },
        });
        await cliente.AnexadoAsync(Cliente.Id(completo));
        await Cliente.ExigirAsync(
            await cliente.PostAsync($"/api/lancamentos/{Cliente.Id(completo)}/transferencias", new { regraIds = new[] { regra } }), HttpStatusCode.OK);
        var fixa = new { tipo = "fixa", frequencia = "mensal" };
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-80, luz), Hoje, recorrencia: fixa, descricao: "Fixa"));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(
            cartao, Lancar.Item(-1_000, casa), Hoje, recorrencia: new { tipo = "parcelada", frequencia = "mensal", parcelas = 3 }, descricao: "Compra"));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-100), Hoje, recorrencia: new { tipo = "parcelada", frequencia = "mensal", parcelas = 3 }, descricao: "Centavo"));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Para(dolar, -500, 100), Hoje, Hoje, descricao: "Câmbio"));
        var errado = await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-60), Hoje, Hoje, descricao: "Errado"));
        await cliente.AgirAsync(errado, "lancamentos", "estornar", new { });
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, "/api/preferencias", 0, new { painel = new[] { "saldos" }, avisarVencimentos = true, avisarPorEmail = false, antecedenciaDias = 3, hora = 9 }),
            HttpStatusCode.OK);
        return cliente;
    }
}
