using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace Api.Tests;

public sealed class ImportacaoTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private static readonly DateOnly Hoje = Lancar.Hoje;

    [Fact]
    public async Task ReimportarNaoDuplicaENaoRessuscitaDeixaRefazer()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("Banco");
        var ofx = Ofx(("F1", Hoje, "-10.00", "Padaria"), ("F2", Hoje.AddDays(-1), "50.00", "Pix"));
        var csv = $"Data;Descrição;Valor\n{Hoje:dd/MM/yyyy};Café;-5,00\n{Hoje:dd/MM/yyyy};Café;-5,00\n";

        foreach (var arquivo in new[] { ofx, csv })
        {
            var previa = await PreviaAsync(cliente, arquivo, conta);
            Assert.Equal(["nova", "nova"], Situacoes(previa));
            Assert.Equal(2, (await AplicarAsync(cliente, previa)).GetProperty("criados").GetInt32());
            Assert.Equal(2, (await AplicarAsync(cliente, previa)).GetProperty("repetidos").GetInt32());
            Assert.Equal(["repetida", "repetida"], Situacoes(await PreviaAsync(cliente, arquivo, conta)));
        }

        Assert.Equal((3_000, 3_000), await cliente.SaldoAsync(conta));
        var pix = (await cliente.TodosAsync()).Single(l => l.Texto("descricao") == "Pix");
        Assert.Equal("confirmado", pix.Texto("status"));
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/lancamentos/{Cliente.Id(pix)}", Cliente.Rev(pix)), HttpStatusCode.NoContent);
        var refeita = await PreviaAsync(cliente, ofx, conta);
        Assert.Equal(["repetida", "nova"], Situacoes(refeita));
        await AplicarAsync(cliente, refeita);
        Assert.Equal((3_000, 3_000), await cliente.SaldoAsync(conta));
    }

    [Fact]
    public async Task CasaComLancamentoProximoEConfirma()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("Banco", 100_000);
        var carteira = await cliente.CriarContaAsync("Carteira");
        var agendado = await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-9_000), Hoje.AddDays(1), descricao: "Luz"));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-7_000), Hoje.AddDays(4), descricao: "Longe"));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Para(carteira, -2_000), Hoje, Hoje));

        var previa = await PreviaAsync(cliente, Ofx(("1", Hoje, "-90.00", "ENEL"), ("2", Hoje, "-70.00", "X"), ("3", Hoje, "-90.00", "ENEL 2")), conta);
        Assert.Equal(["casada", "nova", "nova"], Situacoes(previa));
        Assert.Equal(Cliente.Id(agendado), Linhas(previa)[0].GetProperty("casamento").GetProperty("lancamentoId").GetGuid());
        var resultado = await AplicarAsync(cliente, previa);
        Assert.Equal((2, 1), (resultado.GetProperty("criados").GetInt32(), resultado.GetProperty("casados").GetInt32()));
        var luz = (await cliente.TodosAsync()).Single(l => l.Texto("descricao") == "Luz");
        Assert.Equal("confirmado", luz.Texto("status"));
        Assert.Equal(Hoje, luz.Data("dataEfetiva"));

        var entrada = await PreviaAsync(cliente, Ofx(("9", Hoje, "20.00", "Transferência recebida")), carteira);
        Assert.Equal(["casada"], Situacoes(entrada));
        await AplicarAsync(cliente, entrada);
        Assert.Equal((2_000, 2_000), await cliente.SaldoAsync(carteira));
    }

    [Fact]
    public async Task ExportadoVoltaIgualEmOutroEspaco()
    {
        var origem = await PrepararAsync();
        var destino = await PrepararAsync();
        var (banco, carteira, luz, tag, contato) = origem;
        await banco.Cliente.CriarAsync("lancamentos", new
        {
            contaId = banco.Id, descricao = "Misto", dataPrevista = Hoje, dataEfetiva = Hoje, dataCompetencia = Hoje.AddMonths(-1),
            contatoId = contato, tagIds = new[] { tag }, observacao = "nota",
            itens = new[] { Lancar.Item(-700, luz), Lancar.Item(-300) },
        });
        await banco.Cliente.CriarAsync("lancamentos", Lancar.Dados(banco.Id, Lancar.Para(carteira, -2_000), Hoje.AddDays(2)));
        await banco.Cliente.CriarAsync("lancamentos", Lancar.Dados(banco.Id, Lancar.Item(5_000), Hoje, Hoje, descricao: "Venda"));

        foreach (var formato in new[] { "xlsx", "csv" })
        {
            var arquivo = await banco.Cliente.Http.GetByteArrayAsync($"/api/lancamentos/exportar?formato={formato}");
            Assert.Equal(["casada", "casada", "casada"], Situacoes(await PreviaAsync(banco.Cliente, arquivo)));
            var previa = await PreviaAsync(destino.Banco.Cliente, arquivo);
            Assert.All(Linhas(previa), l => Assert.Empty(l.GetProperty("avisos").EnumerateArray()));
            Assert.All(Situacoes(previa), s => Assert.Equal(formato == "xlsx" ? "nova" : "repetida", s));
            await AplicarAsync(destino.Banco.Cliente, previa);
        }

        Assert.Equal((4_000, 4_000), await destino.Banco.Cliente.SaldoAsync(destino.Banco.Id, Hoje));
        Assert.Equal((0, 2_000), await destino.Banco.Cliente.SaldoAsync(destino.Carteira, Hoje.AddDays(2)));
        var misto = (await destino.Banco.Cliente.TodosAsync()).Single(l => l.Texto("descricao") == "Misto");
        Assert.Equal([-700, -300], misto.GetProperty("itens").EnumerateArray().Select(i => i.Valor()));
        Assert.Equal(destino.Luz, misto.GetProperty("itens")[0].GetProperty("categoriaId").GetGuid());
        Assert.Equal(destino.Contato, misto.GetProperty("contatoId").GetGuid());
        Assert.Equal(destino.Tag, misto.GetProperty("tagIds")[0].GetGuid());
        Assert.Equal(Hoje.AddMonths(-1), misto.Data("dataCompetencia"));
    }

    [Fact]
    public async Task PreviaExplicaOQueNaoEntendeEInverteSinal()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("Banco");
        const string Csv = "date,title,amount,categoria\n2026-12-01,Mercado,10.00,Nada\n2026-13-01,Ruim,1.00,\n2026-12-02,Zero,0,\n";
        var linhas = Linhas(await PreviaAsync(cliente, Csv, conta, true));
        Assert.Equal(["nova", "invalida", "invalida"], linhas.Select(l => l.Texto("situacao")));
        Assert.Equal(-1_000, linhas[0].Valor());
        Assert.Equal("Categoria não encontrada: Nada", linhas[0].GetProperty("avisos")[0].GetString());
        Assert.All(Situacoes(await PreviaAsync(cliente, Csv)), s => Assert.Equal("invalida", s));
        await Cliente.ExigirAsync(await EnviarAsync(cliente, "%PDF-1"u8.ToArray(), conta), HttpStatusCode.BadRequest, "arquivo_invalido");
        await Cliente.ExigirAsync(await EnviarAsync(cliente, "OFXHEADER\n<OFX></OFX>"u8.ToArray(), conta), HttpStatusCode.BadRequest, "arquivo_vazio");
        Assert.True((await cliente.Http.GetAsync("/api/importacoes/modelo")).IsSuccessStatusCode);
        await Cliente.ExigirAsync(await cliente.PostAsync("/api/importacoes", new { linhas = Array.Empty<object>() }), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ImportacaoRespeitaTenantModuloEConta()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var conta = await dono.CriarContaAsync("Secreta");
        var leitura = await dono.CriarContaAsync("Leitura");
        var intruso = await servidor.NovoCliente().CadastrarAsync();
        var propria = await intruso.CriarContaAsync("Banco");
        var ofx = Encoding.UTF8.GetBytes(Ofx(("1", Hoje, "-10.00", "X")));
        var lancamento = await dono.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-1_000), Hoje, Hoje));
        var previa = await PreviaAsync(dono, ofx, conta);
        Assert.Equal(["casada"], Situacoes(previa));
        Assert.Equal(["nova"], Situacoes(await PreviaAsync(intruso, ofx, propria)));

        await Cliente.ExigirAsync(await EnviarAsync(intruso, ofx, conta), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(
            await intruso.PostAsync("/api/importacoes", Corpo(previa, l => l["lancamentoId"] = null)), HttpStatusCode.BadRequest, "referencia_invalida");
        await Cliente.ExigirAsync(
            await intruso.PostAsync("/api/importacoes", Corpo(previa, l => l["contaId"] = propria)), HttpStatusCode.NotFound);

        var restrito = await dono.RestringirAsync(servidor, new { lancamentos = "escrita" }, new() { [leitura] = "leitura" });
        await Cliente.ExigirAsync(await EnviarAsync(restrito, ofx, conta), HttpStatusCode.NotFound);
        Assert.Equal(["invalida"], Situacoes(await PreviaAsync(restrito, ofx, leitura)));
        await Cliente.ExigirAsync(
            await restrito.PostAsync("/api/importacoes", Corpo(previa, l => (l["contaId"], l["lancamentoId"]) = (leitura, null))), HttpStatusCode.Forbidden);
        var semModulo = await dono.RestringirAsync(servidor, new { lancamentos = "leitura" }, new() { [conta] = "escrita" });
        await Cliente.ExigirAsync(await EnviarAsync(semModulo, ofx, conta), HttpStatusCode.Forbidden);
        await Cliente.ExigirAsync(await semModulo.PostAsync("/api/importacoes", Corpo(previa)), HttpStatusCode.Forbidden);
        Assert.Equal(Cliente.Rev(lancamento), Cliente.Rev(Assert.Single(await dono.TodosAsync())));
    }

    [Fact]
    public async Task RegraPreenchePreviaEConciliaAoImportar()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("Banco");
        var mercado = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "Mercado", tipo = "despesa" }));
        var vendas = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "Vendas", tipo = "receita" }));
        var feira = Cliente.Id(await cliente.CriarAsync("contatos", new { nome = "Feira", tipo = "fornecedor" }));
        await cliente.CriarAsync("regras", new { nome = "pao", categoriaId = vendas });
        await cliente.CriarAsync("regras", new { nome = "PÃO de açúcar", categoriaId = mercado, contatoId = feira });

        var previa = await PreviaAsync(
            cliente, Ofx(("1", Hoje, "-10.00", "COMPRA PAO DE ACUCAR 12"), ("2", Hoje, "20.00", "Pão"), ("3", Hoje, "-5.00", "Outro")), conta);
        var itens = Linhas(previa).ConvertAll(l => l.GetProperty("dados").GetProperty("itens")[0].GetProperty("categoriaId"));
        Assert.Equal((mercado, vendas, JsonValueKind.Null), (itens[0].GetGuid(), itens[1].GetGuid(), itens[2].ValueKind));
        Assert.Equal(feira, Linhas(previa)[0].GetProperty("dados").GetProperty("contatoId").GetGuid());

        var corpo = Corpo(previa);
        corpo["conciliar"] = true;
        await Cliente.ExigirAsync(await cliente.PostAsync("/api/importacoes", corpo), HttpStatusCode.OK);
        Assert.All(await cliente.TodosAsync(), l => Assert.Equal("conciliado", l.Texto("status")));
    }

    [Fact]
    public async Task LeExtratoEmPdf()
    {
        var construtor = new PdfDocumentBuilder();
        var pagina = construtor.AddPage(PageSize.A4);
        var fonte = construtor.AddStandard14Font(Standard14Font.Helvetica);
        var altura = 800;
        foreach (var linha in new[]
        {
            "Extrato de 01/12/2025 a 10/01/2026", "Data Historico Valor Saldo", "28/12 PIX RECEBIDO 1.250,00 C 1.300,00 C",
            "05/01 SALDO DO DIA 1.300,00", "05 JAN Mercado Central R$ 89,90 -", "09/01/2026 TARIFA -12,00",
        })
        {
            pagina.AddText(linha, 10, new PdfPoint(40, altura -= 20), fonte);
        }

        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var linhas = Linhas(await PreviaAsync(cliente, construtor.Build(), await cliente.CriarContaAsync("Banco")));
        Assert.Equal(
            [("2025-12-28", "PIX RECEBIDO", 125_000), ("2026-01-05", "Mercado Central", -8_990), ("2026-01-09", "TARIFA", -1_200)],
            linhas.Select(l => (l.Texto("data"), l.Texto("descricao"), l.Valor())));
    }

    private static string Ofx(params (string Id, DateOnly Data, string Valor, string Memo)[] linhas) =>
        "OFXHEADER:100\n<OFX><BANKTRANLIST>"
        + string.Concat(linhas.Select(l => $"<STMTTRN><DTPOSTED>{l.Data:yyyyMMdd}<TRNAMT>{l.Valor}<FITID>{l.Id}<MEMO>{l.Memo}</STMTTRN>"))
        + "</BANKTRANLIST></OFX>";

    private static List<JsonElement> Linhas(JsonElement previa) => previa.GetProperty("linhas").EnumerateArray().ToList();

    private static List<string> Situacoes(JsonElement previa) => Linhas(previa).ConvertAll(l => l.Texto("situacao"));

    private static JsonObject Corpo(JsonElement previa, Action<JsonNode>? mudar = null)
    {
        var linhas = new JsonArray();
        foreach (var linha in Linhas(previa).Where(l => l.GetProperty("dados").ValueKind == JsonValueKind.Object))
        {
            var dados = JsonNode.Parse(linha.GetProperty("dados").GetRawText())!;
            if (linha.GetProperty("casamento") is { ValueKind: JsonValueKind.Object } casamento)
            {
                dados["lancamentoId"] = casamento.GetProperty("lancamentoId").GetGuid();
            }

            mudar?.Invoke(dados);
            linhas.Add(dados);
        }

        return new JsonObject { ["linhas"] = linhas };
    }

    private static async Task<JsonElement> AplicarAsync(Cliente cliente, JsonElement previa)
    {
        var resposta = await cliente.PostAsync("/api/importacoes", Corpo(previa));
        await Cliente.ExigirAsync(resposta, HttpStatusCode.OK);
        return await Cliente.CorpoAsync(resposta);
    }

    private static Task<JsonElement> PreviaAsync(Cliente cliente, string arquivo, Guid? conta = null, bool inverter = false) =>
        PreviaAsync(cliente, Encoding.UTF8.GetBytes(arquivo), conta, inverter);

    private static async Task<JsonElement> PreviaAsync(Cliente cliente, byte[] arquivo, Guid? conta = null, bool inverter = false)
    {
        var resposta = await EnviarAsync(cliente, arquivo, conta, inverter);
        await Cliente.ExigirAsync(resposta, HttpStatusCode.OK);
        return await Cliente.CorpoAsync(resposta);
    }

    private static Task<HttpResponseMessage> EnviarAsync(Cliente cliente, byte[] arquivo, Guid? conta = null, bool inverter = false)
    {
        var corpo = new MultipartFormDataContent { { new ByteArrayContent(arquivo), "arquivo", "extrato" } };
        if (conta is { } id)
        {
            corpo.Add(new StringContent(id.ToString()), "contaId");
        }

        corpo.Add(new StringContent(inverter ? "true" : "false"), "inverter");
        return cliente.Http.PostAsync("/api/importacoes/previa", corpo);
    }

    private async Task<((Cliente Cliente, Guid Id) Banco, Guid Carteira, Guid Luz, Guid Tag, Guid Contato)> PrepararAsync()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var banco = await cliente.CriarContaAsync("Banco");
        var carteira = await cliente.CriarContaAsync("Carteira");
        var casa = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "Casa", tipo = "despesa" }));
        var luz = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "Luz", tipo = "despesa", paiId = casa }));
        var contato = Cliente.Id(await cliente.CriarAsync("contatos", new { nome = "Enel", tipo = "fornecedor" }));
        return ((cliente, banco), carteira, luz, Cliente.Id(await cliente.CriarTagAsync("fixo")), contato);
    }
}
