using System.Net;
using System.Text.Json;
using Dominio.Comum;
using Dominio.Transferencias;

namespace Api.Tests;

public sealed class TransferenciasTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private static readonly DateOnly Hoje = Lancar.Hoje;

    [Theory]
    [InlineData(1_000, 500_000, 50_000)]
    [InlineData(1_250, 101, 13)]
    [InlineData(10_000, 77, 77)]
    [InlineData(1_000, 4, 0)]
    [InlineData(1_000, -500, 0)]
    public void PercentualArredondaNoCentavo(int percentual, long entrada, long esperado)
    {
        var regra = new TransferenciaProgramada();
        regra.Definir(Guid.NewGuid(), Guid.NewGuid(), TipoTransferencia.Percentual, percentual, null);
        Assert.Equal(esperado, regra.Calcular(entrada));
        Assert.Throws<ErroAplicacao>(() => regra.Definir(Guid.NewGuid(), Guid.NewGuid(), TipoTransferencia.Percentual, percentual, 1));
    }

    [Fact]
    public async Task EntradaSugereETransfereUmaVezSo()
    {
        var (cliente, banco, inter) = await PrepararAsync();
        var dizimo = await RegraAsync(cliente, banco, inter, 1_000);
        var fixa = Cliente.Id(await cliente.CriarAsync("transferencias", new { nome = "Fixa", contaOrigemId = banco, contaDestinoId = inter, tipo = "valor", valorCentavos = 2_000 }));
        var pausada = Cliente.Id(await cliente.CriarAsync(
            "transferencias", new { nome = "Pausada", contaOrigemId = banco, contaDestinoId = inter, tipo = "valor", valorCentavos = 1, arquivada = true }));
        var entrada = await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(500_000), Hoje.AddDays(-2), Hoje.AddDays(-1), descricao: "Salário"));

        var sugestoes = await SugerirAsync(cliente, entrada);
        Assert.Equal([(dizimo, 50_000L), (fixa, 2_000L)], sugestoes.Select(s => (s.GetProperty("regraId").GetGuid(), s.Valor())));
        Assert.Equal((1, 0), await AplicarAsync(cliente, entrada, dizimo));
        Assert.Equal((0, 0), await AplicarAsync(cliente, entrada, dizimo, pausada));
        Assert.Equal(fixa, Assert.Single(await SugerirAsync(cliente, entrada)).GetProperty("regraId").GetGuid());
        Assert.Equal((450_000, 450_000), await cliente.SaldoAsync(banco));
        Assert.Equal((50_000, 50_000), await cliente.SaldoAsync(inter));

        var transferencia = Assert.Single(await cliente.TodosAsync("tipo=transferencia"));
        Assert.Equal((Hoje.AddDays(-2), Hoje.AddDays(-1)), (transferencia.Data(), transferencia.Data("dataEfetiva")));
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/lancamentos/{Cliente.Id(transferencia)}", Cliente.Rev(transferencia)), HttpStatusCode.NoContent);
        Assert.Equal((1, 0), await AplicarAsync(cliente, entrada, dizimo));
        Assert.Equal((50_000, 50_000), await cliente.SaldoAsync(inter));
    }

    [Fact]
    public async Task EntradaAgendadaAgendaEDepoisConfirmaComOValorFinal()
    {
        var (cliente, banco, inter) = await PrepararAsync();
        var regra = await RegraAsync(cliente, banco, inter, 1_000);
        var entrada = await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(10_000), Hoje.AddDays(3)));
        Assert.Equal((1, 0), await AplicarAsync(cliente, entrada, regra));
        Assert.Empty(await SugerirAsync(cliente, entrada));
        Assert.Equal((0, 1_000), await cliente.SaldoAsync(inter, Hoje.AddDays(3)));
        Assert.Equal((0, 1_000), await AcompanharAsync(cliente, regra, Hoje, Hoje.AddDays(3)));

        await cliente.AgirAsync(entrada, "lancamentos", "confirmar", new { dataEfetiva = Hoje, valorCentavos = 20_000 });
        var sugestao = Assert.Single(await SugerirAsync(cliente, entrada));
        Assert.True(sugestao.GetProperty("jaAgendada").GetBoolean());
        Assert.Equal(2_000, sugestao.Valor());
        Assert.Equal((0, 1), await AplicarAsync(cliente, entrada, regra));
        Assert.Equal((2_000, 2_000), await cliente.SaldoAsync(inter));
        Assert.Single(await cliente.TodosAsync("tipo=transferencia"));
        Assert.Equal((2_000, 0), await AcompanharAsync(cliente, regra, Hoje, Hoje));
        Assert.Equal((0, 0), await AcompanharAsync(cliente, regra, Hoje.AddDays(-9), Hoje.AddDays(-1)));
        await cliente.AgirAsync(Assert.Single(await cliente.TodosAsync("tipo=transferencia")), "lancamentos", "estornar", new { });
        Assert.Equal((0, 0), await AcompanharAsync(cliente, regra, Hoje, Hoje));
    }

    [Fact]
    public async Task EntradaAgendadaEntraNaPrevisaoAntesEDepoisDeAplicarSemContarDuasVezes()
    {
        var (cliente, banco, inter) = await PrepararAsync();
        var regra = await RegraAsync(cliente, banco, inter, 1_000);
        var data = Hoje.AddDays(3);
        var entrada = await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(10_000), data));

        await ConferirAsync();
        await Cliente.ExigirAsync(
            await cliente.PostAsync($"/api/lancamentos/{Cliente.Id(entrada)}/transferencias", new { regraIds = new[] { regra } }),
            HttpStatusCode.OK);
        await ConferirAsync();

        async Task ConferirAsync()
        {
            Assert.Equal(9_000, (await cliente.SaldoAsync(banco, data)).Projetado);
            Assert.Equal(1_000, (await cliente.SaldoAsync(inter, data)).Projetado);
            var extrato = await cliente.LerAsync($"/api/contas/{inter}/extrato?de={Hoje:yyyy-MM-dd}&ate={data:yyyy-MM-dd}");
            Assert.Equal(1_000, Assert.Single(extrato.GetProperty("itens").EnumerateArray()).Valor());
            var acompanhamento = await cliente.LerAsync($"/api/transferencias/acompanhamento?de={Hoje:yyyy-MM-dd}&ate={data:yyyy-MM-dd}");
            Assert.Equal(1_000, Assert.Single(acompanhamento.EnumerateArray()).GetProperty("agendadoCentavos").GetInt64());
            var depois = data.AddMonths(2);
            var adiante = Assert.Single((await cliente.LerAsync(
                $"/api/transferencias/acompanhamento?de={depois:yyyy-MM-dd}&ate={depois:yyyy-MM-dd}")).EnumerateArray());
            Assert.Equal(0, adiante.GetProperty("agendadoCentavos").GetInt64());
            Assert.Equal(1_000, adiante.GetProperty("acumuladoCentavos").GetInt64());
        }
    }

    [Fact]
    public async Task SoReceitaDaContaDeOrigemGeraSugestao()
    {
        var (cliente, banco, inter) = await PrepararAsync();
        await RegraAsync(cliente, banco, inter, 1_000);
        var despesa = await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-100), Hoje, Hoje));
        var recebida = await cliente.CriarAsync("lancamentos", Lancar.Dados(inter, Lancar.Para(banco, -100), Hoje, Hoje));
        var outraConta = await cliente.CriarAsync("lancamentos", Lancar.Dados(inter, Lancar.Item(1_000), Hoje, Hoje));
        var estorno = await cliente.AgirAsync(despesa, "lancamentos", "estornar", new { });
        foreach (var lancamento in new[] { despesa, recebida, outraConta, estorno })
        {
            Assert.Empty(await SugerirAsync(cliente, lancamento));
        }

        var mista = await cliente.CriarAsync("lancamentos", new
        {
            contaId = banco, descricao = "Mista", dataPrevista = Hoje, itens = new[] { Lancar.Item(10_000), Lancar.Item(-3_000) },
        });
        Assert.Equal(1_000, Assert.Single(await SugerirAsync(cliente, mista)).Valor());
    }

    [Fact]
    public async Task RegraValidaContasEValores()
    {
        var (cliente, banco, inter) = await PrepararAsync();
        var (_, alheia, _) = await PrepararAsync();
        var dolar = Cliente.Id(await cliente.CriarAsync("contas", new { nome = "Dólar", tipo = "corrente", moeda = "USD" }));
        var cartao = Cliente.Id(await cliente.CriarAsync("cartoes", new { nome = "Visa", diaVencimento = 10, diasFechamento = 7, tipoLimite = "indefinido" }));
        foreach (var (destino, tipo, percentual, valor, codigo) in new (Guid, string, int?, long?, string)[]
        {
            (banco, "percentual", 1_000, null, "destino_igual_origem"),
            (inter, "percentual", 0, null, "percentual_invalido"),
            (inter, "percentual", 10_001, null, "percentual_invalido"),
            (inter, "valor", null, 0, "valor_invalido"),
            (inter, "valor", 10, 10, "percentual_invalido"),
            (alheia, "percentual", 1_000, null, "referencia_invalida"),
            (dolar, "percentual", 1_000, null, "moedas_diferentes"),
            (cartao, "percentual", 1_000, null, "conta_de_cartao"),
        })
        {
            await Cliente.ExigirAsync(
                await cliente.PostAsync("/api/transferencias", new { nome = "X", contaOrigemId = banco, contaDestinoId = destino, tipo, percentualCentesimos = percentual, valorCentavos = valor }),
                HttpStatusCode.BadRequest,
                codigo);
        }

        await RegraAsync(cliente, banco, inter, 1_000);
        var conta = await cliente.LerAsync($"/api/contas/{inter}");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/contas/{inter}", Cliente.Rev(conta)), HttpStatusCode.Conflict, "em_uso");
    }

    [Fact]
    public async Task TransferenciasRespeitamTenantModuloEConta()
    {
        var (dono, banco, inter) = await PrepararAsync();
        var (intruso, bancoIntruso, _) = await PrepararAsync();
        var regra = await RegraAsync(dono, banco, inter, 1_000);
        var entrada = await dono.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(1_000), Hoje, Hoje));
        var propria = await intruso.CriarAsync("lancamentos", Lancar.Dados(bancoIntruso, Lancar.Item(1_000), Hoje, Hoje));
        var rota = $"/api/transferencias/{regra}";
        var doLancamento = $"/api/lancamentos/{Cliente.Id(entrada)}/transferencias";
        var periodo = $"/api/transferencias/acompanhamento?de={Hoje:yyyy-MM-dd}&ate={Hoje:yyyy-MM-dd}";
        var dados = new { nome = "X", contaOrigemId = banco, contaDestinoId = inter, tipo = "percentual", percentualCentesimos = 1 };
        var aplicar = new { regraIds = new[] { regra } };
        var soBanco = await dono.RestringirAsync(servidor, new { lancamentos = "escrita", cadastros = "escrita" }, new() { [banco] = "escrita" });
        foreach (var outro in new[] { intruso, soBanco })
        {
            await Cliente.ExigirAsync(await outro.Http.GetAsync(rota), HttpStatusCode.NotFound);
            await Cliente.ExigirAsync(await outro.EnviarAsync(HttpMethod.Put, rota, 1, dados), HttpStatusCode.NotFound);
            await Cliente.ExigirAsync(await outro.EnviarAsync(HttpMethod.Delete, rota, 1), HttpStatusCode.NotFound);
            await Cliente.ExigirAsync(await outro.PostAsync("/api/transferencias", dados), HttpStatusCode.BadRequest, "referencia_invalida");
            await Cliente.ExigirAsync(await outro.PostAsync(doLancamento, aplicar), HttpStatusCode.NotFound);
            Assert.Empty((await outro.LerAsync("/api/transferencias")).GetProperty("itens").EnumerateArray());
            Assert.Empty((await outro.LerAsync(periodo)).EnumerateArray());
            var mudancas = (await outro.LerAsync("/api/sync?desde=0&limite=500")).GetProperty("mudancas").EnumerateArray();
            Assert.DoesNotContain(mudancas, m => m.Texto("entidade") == "transferenciaprogramada" && m.GetProperty("dados").ValueKind != JsonValueKind.Null);
        }

        await Cliente.ExigirAsync(await intruso.Http.GetAsync(doLancamento), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(
            await intruso.PostAsync($"/api/lancamentos/{Cliente.Id(propria)}/transferencias", aplicar), HttpStatusCode.NotFound);
        Assert.Empty(await SugerirAsync(soBanco, entrada));

        var leitor = await dono.RestringirAsync(servidor, new { lancamentos = "leitura" }, new() { [banco] = "leitura", [inter] = "leitura" });
        Assert.Single((await leitor.LerAsync(periodo)).EnumerateArray());
        await Cliente.ExigirAsync(await leitor.PostAsync("/api/transferencias", dados), HttpStatusCode.Forbidden);
        await Cliente.ExigirAsync(await leitor.Http.GetAsync(doLancamento), HttpStatusCode.Forbidden);
        await Cliente.ExigirAsync(await leitor.PostAsync(doLancamento, aplicar), HttpStatusCode.Forbidden);
        Assert.Single(await dono.TodosAsync());
        var doDono = (await dono.LerAsync("/api/sync?desde=0&limite=500")).GetProperty("mudancas").EnumerateArray();
        Assert.Single(doDono, m => m.Texto("entidade") == "transferenciaprogramada" && m.GetProperty("dados").ValueKind != JsonValueKind.Null);
    }

    private static async Task<Guid> RegraAsync(Cliente cliente, Guid origem, Guid destino, int percentualCentesimos) =>
        Cliente.Id(await cliente.CriarAsync(
            "transferencias", new { nome = "Dez por cento", contaOrigemId = origem, contaDestinoId = destino, tipo = "percentual", percentualCentesimos }));

    private static async Task<List<JsonElement>> SugerirAsync(Cliente cliente, JsonElement entrada) =>
        (await cliente.LerAsync($"/api/lancamentos/{Cliente.Id(entrada)}/transferencias")).EnumerateArray().ToList();

    private static async Task<(int Criadas, int Confirmadas)> AplicarAsync(Cliente cliente, JsonElement entrada, params Guid[] regraIds)
    {
        var resposta = await cliente.PostAsync($"/api/lancamentos/{Cliente.Id(entrada)}/transferencias", new { regraIds });
        await Cliente.ExigirAsync(resposta, HttpStatusCode.OK);
        var corpo = await Cliente.CorpoAsync(resposta);
        return (corpo.GetProperty("criadas").GetInt32(), corpo.GetProperty("confirmadas").GetInt32());
    }

    private static async Task<(long Confirmado, long Agendado)> AcompanharAsync(Cliente cliente, Guid regra, DateOnly de, DateOnly ate)
    {
        var linha = (await cliente.LerAsync($"/api/transferencias/acompanhamento?de={de:yyyy-MM-dd}&ate={ate:yyyy-MM-dd}"))
            .EnumerateArray().Single(l => l.GetProperty("regraId").GetGuid() == regra);
        return (linha.GetProperty("confirmadoCentavos").GetInt64(), linha.GetProperty("agendadoCentavos").GetInt64());
    }

    private async Task<(Cliente Cliente, Guid Banco, Guid Inter)> PrepararAsync()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        return (cliente, await cliente.CriarContaAsync("Banco"), await cliente.CriarContaAsync("Inter"));
    }
}
