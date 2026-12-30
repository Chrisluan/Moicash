using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace Api.Tests;

public sealed class RelatoriosTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private static readonly DateOnly Hoje = Lancar.Hoje;

    [Fact]
    public async Task CaixaNaoContaOCartaoDuasVezes()
    {
        var (cliente, banco, cartao) = await PrepararAsync();
        var compra = await cliente.CriarAsync("lancamentos", Lancar.Dados(cartao, Lancar.Item(-20_000), Hoje, Hoje));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-5_000), Hoje, Hoje));
        var vencimento = await VencimentoAsync(cliente, cartao, compra);

        await ConferirAsync();
        var competencia = compra.GetProperty("fatura").Data("competencia");
        await Cliente.ExigirAsync(
            await cliente.PostAsync($"/api/cartoes/{cartao}/faturas/{competencia:yyyy-MM-dd}/fechar", new { valorCentavos = 20_000, agendarPagamento = true }),
            HttpStatusCode.OK);
        await ConferirAsync();
        var pagamento = Assert.Single(await cliente.TodosAsync("tipo=transferencia"));
        await cliente.AgirAsync(pagamento, "lancamentos", "confirmar", new { dataEfetiva = Hoje });
        await ConferirAsync(true);

        async Task ConferirAsync(bool pago = false)
        {
            Assert.Equal(-25_000, await DespesasAsync(cliente, Hoje, Hoje, "competencia"));
            Assert.Equal(-5_000, await DespesasAsync(cliente, Hoje, Hoje, "caixa"));
            Assert.Equal(-20_000, await DespesasAsync(cliente, vencimento, vencimento, "caixa"));
            Assert.Equal(-25_000, await DespesasAsync(cliente, Hoje, vencimento, "caixa"));
            var fluxo = await cliente.LerAsync($"/api/relatorios/fluxo?{Entre(Hoje, vencimento)}");
            Assert.Equal(100_000, fluxo.GetProperty("saldoInicialCentavos").GetInt64());
            Assert.Equal(75_000, fluxo.GetProperty("saldoFinalCentavos").GetInt64());
            var meses = fluxo.GetProperty("meses").EnumerateArray().ToList();
            Assert.Equal(-5_000, meses.Sum(m => m.GetProperty("despesasCentavos").GetInt64()));
            Assert.Equal(-20_000, meses.Sum(m => m.GetProperty("faturasCentavos").GetInt64()));
            var balanco = await cliente.LerAsync($"/api/relatorios/balanco?data={Hoje:yyyy-MM-dd}");
            Assert.Equal(75_000, balanco.GetProperty("patrimonioCentavos").GetInt64());
            Assert.Equal(pago ? 0 : -20_000, balanco.GetProperty("totalPassivosCentavos").GetInt64());
        }
    }

    [Fact]
    public async Task FluxoDiarioCorreOSaldoECalculaOMinimo()
    {
        var (cliente, banco, cartao) = await PrepararAsync();
        var carteira = await cliente.CriarContaAsync("Carteira", 0);
        Assert.Equal(0, (await cliente.LerAsync($"/api/relatorios/fluxo-diario?{Entre(Hoje, Hoje)}")).GetProperty("minimoCentavos").GetInt64());

        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-60_000), Hoje.AddDays(-60), Hoje.AddDays(-60)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Para(carteira, -1_000), Hoje.AddDays(-5), Hoje.AddDays(-5)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-10_000), Hoje.AddDays(-3)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-50_000), Hoje.AddDays(2)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(70_000), Hoje.AddDays(3)));
        var compra = await cliente.CriarAsync("lancamentos", Lancar.Dados(cartao, Lancar.Item(-20_000), Hoje, Hoje));
        var vencimento = await VencimentoAsync(cliente, cartao, compra);

        var fluxo = await cliente.LerAsync($"/api/relatorios/fluxo-diario?{Entre(Hoje.AddDays(-1), vencimento)}");
        var dias = fluxo.GetProperty("dias").EnumerateArray().ToDictionary(d => d.Data("data"));
        long Saldo(DateOnly dia) => dias[dia].GetProperty("saldoCentavos").GetInt64();
        Assert.Equal(vencimento.DayNumber - Hoje.DayNumber + 2, dias.Count);
        Assert.Equal(40_000, fluxo.GetProperty("saldoInicialCentavos").GetInt64());
        Assert.Equal([40_000, 30_000, -20_000, 50_000], new[] { -1, 0, 2, 3 }.Select(d => Saldo(Hoje.AddDays(d))));
        Assert.Equal(-20_000, dias[vencimento].GetProperty("movimentoCentavos").GetInt64());
        Assert.Equal(30_000, fluxo.GetProperty("saldoFinalCentavos").GetInt64());
        Assert.Equal(7_000, fluxo.GetProperty("minimoCentavos").GetInt64());
        var soCarteira = await cliente.LerAsync($"/api/relatorios/fluxo-diario?{Entre(Hoje, Hoje)}&contas={carteira}");
        Assert.Equal(1_000, soCarteira.GetProperty("saldoFinalCentavos").GetInt64());
        Assert.Equal(
            fluxo.GetProperty("saldoFinalCentavos").GetInt64(),
            (await cliente.LerAsync($"/api/relatorios/fluxo?{Entre(Hoje.AddDays(-1), vencimento)}")).GetProperty("saldoFinalCentavos").GetInt64());

        Assert.Equal(365, (await cliente.LerAsync("/api/relatorios/fluxo-diario?de=2026-01-01&ate=2026-12-31")).GetProperty("dias").GetArrayLength());
        foreach (var periodo in new[] { "de=2026-01-01&ate=2027-01-01", "de=2026-02-02&ate=2026-02-01" })
        {
            await Cliente.ExigirAsync(
                await cliente.Http.GetAsync($"/api/relatorios/fluxo-diario?{periodo}"), HttpStatusCode.BadRequest, "periodo_invalido");
        }
    }

    [Fact]
    public async Task ResumoAgrupaSomaTotaisEDetalhaOsItens()
    {
        var (cliente, banco, _) = await PrepararAsync();
        var casa = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "Casa", tipo = "despesa" }));
        var luz = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "Luz", tipo = "despesa", paiId = casa }));
        var tags = new[] { Cliente.Id(await cliente.CriarTagAsync("x")), Cliente.Id(await cliente.CriarTagAsync("y")) };
        var euro = await cliente.CriarContaAsync("Euro", 0, "EUR");
        var mes = new DateOnly(Hoje.Year, Hoje.Month, 1);
        await cliente.CriarAsync("lancamentos", new
        {
            contaId = banco, descricao = "Misto", dataPrevista = mes, dataEfetiva = mes, tagIds = tags,
            itens = new[] { Lancar.Item(-700, luz), Lancar.Item(-300) },
        });
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-50, luz), mes.AddMonths(-1), mes.AddMonths(-1)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(2_000), mes));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(euro, Lancar.Item(-9), mes, mes));

        var consulta = $"{Entre(mes.AddMonths(-1), mes)}&agrupar=categoria";
        var resumo = await cliente.LerAsync($"/api/relatorios/resumo?{consulta}");
        Assert.Equal(950, resumo.GetProperty("resultadoCentavos").GetInt64());
        Assert.Equal([-50, 1_000], resumo.GetProperty("meses").EnumerateArray().Select(m => m.GetProperty("resultadoCentavos").GetInt64()));
        var grupos = resumo.GetProperty("grupos").EnumerateArray().ToList();
        Assert.Equal(["Não informado", "Casa › Luz"], grupos.Select(g => g.Texto("nome")));
        Assert.Equal([-50, -700], grupos[1].GetProperty("porMesCentavos").EnumerateArray().Select(v => v.GetInt64()));
        Assert.Equal(-1_050, (await cliente.LerAsync($"/api/relatorios/resumo?{consulta}&somenteConfirmados=true")).GetProperty("resultadoCentavos").GetInt64());
        Assert.Equal(-9, (await cliente.LerAsync($"/api/relatorios/resumo?{consulta}&moeda=EUR")).GetProperty("resultadoCentavos").GetInt64());

        var porTag = await cliente.LerAsync($"/api/relatorios/resumo?{Entre(mes, mes)}&agrupar=tag");
        Assert.Equal([2_000, -1_000, -1_000], porTag.GetProperty("grupos").EnumerateArray().Select(g => g.GetProperty("resultadoCentavos").GetInt64()));
        Assert.Equal(1_000, porTag.GetProperty("resultadoCentavos").GetInt64());
        foreach (var agrupar in new[] { "centro", "projeto", "contato", "conta" })
        {
            Assert.Single((await cliente.LerAsync($"/api/relatorios/resumo?{Entre(mes, mes)}&agrupar={agrupar}")).GetProperty("grupos").EnumerateArray());
        }

        Assert.Equal([-50, -700], (await ItensAsync(cliente, $"{consulta}&grupoId={luz}")).Select(i => i.Valor()));
        Assert.Equal([-300, 2_000], (await ItensAsync(cliente, $"{consulta}&semGrupo=true")).Select(i => i.Valor()).Order());
        Assert.Equal(4, (await ItensAsync(cliente, consulta)).Count);
        Assert.Equal(2, (await ItensAsync(cliente, $"{consulta}&agrupar=tag&grupoId={tags[0]}".Replace("agrupar=categoria&", "", StringComparison.Ordinal))).Count);
        await Cliente.ExigirAsync(
            await cliente.Http.GetAsync($"/api/relatorios/resumo?{Entre(mes, mes.AddYears(9))}"), HttpStatusCode.BadRequest, "periodo_invalido");
    }

    [Fact]
    public async Task PendenciasSeparamVencidasPaginamEIncluemFatura()
    {
        var (cliente, banco, cartao) = await PrepararAsync();
        var compra = await cliente.CriarAsync("lancamentos", Lancar.Dados(cartao, Lancar.Item(-400), Hoje, Hoje));
        var vencimento = await VencimentoAsync(cliente, cartao, compra);
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-100), Hoje.AddDays(-3)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(300), Hoje));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-1), Hoje, Hoje));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Para(await cliente.CriarContaAsync("B"), -7), Hoje));

        var linhas = new List<JsonElement>();
        string? cursor = null;
        do
        {
            var pagina = await cliente.LerAsync($"/api/relatorios/pendencias?ate={vencimento:yyyy-MM-dd}&limite=1&cursor={cursor}");
            var total = Assert.Single(pagina.GetProperty("totais").EnumerateArray());
            Assert.Equal(-100, total.GetProperty("pagarVencidoCentavos").GetInt64());
            Assert.Equal(-400, total.GetProperty("pagarAVencerCentavos").GetInt64());
            Assert.Equal(300, total.GetProperty("receberAVencerCentavos").GetInt64());
            linhas.AddRange(pagina.GetProperty("itens").EnumerateArray());
            cursor = pagina.GetProperty("proximo").GetString();
        }
        while (cursor is not null);

        Assert.Equal([-100, 300, -400], linhas.Select(l => l.Valor()));
        Assert.Equal([true, false, false], linhas.Select(l => l.GetProperty("vencida").GetBoolean()));
        Assert.Equal(cartao, linhas[2].GetProperty("cartaoId").GetGuid());
        var doPeriodo = await cliente.LerAsync($"/api/relatorios/pendencias?{Entre(Hoje, vencimento)}");
        Assert.Equal([300, -400], doPeriodo.GetProperty("itens").EnumerateArray().Select(l => l.Valor()));
        Assert.Equal(0, doPeriodo.GetProperty("totais")[0].GetProperty("pagarVencidoCentavos").GetInt64());
        var depois = await cliente.LerAsync($"/api/relatorios/pendencias?{Entre(vencimento.AddDays(1), vencimento.AddDays(9))}");
        Assert.Empty(depois.GetProperty("itens").EnumerateArray());
    }

    [Fact]
    public async Task ExportaCsvProtegidoEPlanilhaValida()
    {
        var (cliente, banco, _) = await PrepararAsync();
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-123_456), Hoje, Hoje, descricao: "=1+1;\"x\" ç"));
        var resposta = await cliente.Http.GetAsync("/api/lancamentos/exportar?formato=csv");
        var bytes = await resposta.Content.ReadAsByteArrayAsync();
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        var csv = Encoding.UTF8.GetString(bytes);
        Assert.Contains("\"'=1+1;\"\"x\"\" ç\"", csv, StringComparison.Ordinal);
        Assert.Contains(";-1234,56;", csv, StringComparison.Ordinal);
        Assert.Contains(Hoje.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), csv, StringComparison.Ordinal);
        Assert.Equal("lancamentos.csv", resposta.Content.Headers.ContentDisposition!.FileName);

        foreach (var relatorio in new[] { "totais", "evolucao", "itens", "fluxo", "pendencias", "balanco", "metas" })
        {
            var planilha = await cliente.Http.GetByteArrayAsync($"/api/relatorios/exportar/{relatorio}?{Entre(Hoje, Hoje)}&formato=xlsx");
            using var pacote = new ZipArchive(new MemoryStream(planilha));
            foreach (var parte in pacote.Entries)
            {
                await using var conteudo = parte.Open();
                Assert.NotNull((await XDocument.LoadAsync(conteudo, LoadOptions.None, default)).Root);
            }

            Assert.Contains(pacote.Entries, e => e.FullName == "xl/worksheets/sheet1.xml");
        }

        await Cliente.ExigirAsync(
            await cliente.Http.GetAsync($"/api/relatorios/exportar/nada?{Entre(Hoje, Hoje)}"), HttpStatusCode.BadRequest, "filtro_invalido");
    }

    [Fact]
    public async Task RelatoriosRespeitamTenantModuloEConta()
    {
        var (dono, banco, _) = await PrepararAsync();
        var (intruso, _, _) = await PrepararAsync();
        var visivel = await dono.CriarContaAsync("Visível", 10);
        await dono.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(-777_00), Hoje, descricao: "Segredo"));
        var grupo = Cliente.Id(await dono.CriarAsync("categorias", new { nome = "Segredo", tipo = "despesa" }));
        var rotas = new[]
        {
            $"resumo?{Entre(Hoje, Hoje)}", $"itens?{Entre(Hoje, Hoje)}", $"itens?{Entre(Hoje, Hoje)}&grupoId={grupo}",
            $"fluxo?{Entre(Hoje, Hoje)}", $"fluxo-diario?{Entre(Hoje, Hoje)}", $"balanco?data={Hoje:yyyy-MM-dd}", $"pendencias?ate={Hoje:yyyy-MM-dd}",
            $"exportar/itens?{Entre(Hoje, Hoje)}&formato=csv", $"exportar/pendencias?{Entre(Hoje, Hoje)}&formato=csv",
            $"exportar/balanco?{Entre(Hoje, Hoje)}&formato=csv",
        };
        var restrito = await dono.RestringirAsync(
            servidor, new { lancamentos = "leitura", relatorios = "leitura" }, new() { [visivel] = "leitura" });
        foreach (var rota in rotas)
        {
            Assert.True((await dono.Http.GetAsync($"/api/relatorios/{rota}")).IsSuccessStatusCode, rota);
            foreach (var outro in new[] { intruso, restrito })
            {
                var texto = await outro.Http.GetStringAsync($"/api/relatorios/{rota}");
                Assert.DoesNotContain("Segredo", texto, StringComparison.Ordinal);
                Assert.DoesNotContain("77700", texto, StringComparison.Ordinal);
                Assert.DoesNotContain("777,00", texto, StringComparison.Ordinal);
            }
        }

        Assert.DoesNotContain("Segredo", await intruso.Http.GetStringAsync("/api/lancamentos/exportar?formato=csv"), StringComparison.Ordinal);
        Assert.DoesNotContain("Segredo", await restrito.Http.GetStringAsync("/api/lancamentos/exportar?formato=csv"), StringComparison.Ordinal);
        var semModulo = await dono.RestringirAsync(servidor, new { cadastros = "leitura" }, new() { [banco] = "leitura" });
        foreach (var rota in rotas)
        {
            await Cliente.ExigirAsync(await semModulo.Http.GetAsync($"/api/relatorios/{rota}"), HttpStatusCode.Forbidden);
        }

        await Cliente.ExigirAsync(await semModulo.Http.GetAsync("/api/lancamentos/exportar"), HttpStatusCode.Forbidden);
    }

    private static string Entre(DateOnly de, DateOnly ate) => $"de={de:yyyy-MM-dd}&ate={ate:yyyy-MM-dd}";

    private static async Task<long> DespesasAsync(Cliente cliente, DateOnly de, DateOnly ate, string regime) =>
        (await cliente.LerAsync($"/api/relatorios/resumo?{Entre(de, ate)}&regime={regime}")).GetProperty("despesasCentavos").GetInt64();

    private static async Task<DateOnly> VencimentoAsync(Cliente cliente, Guid cartao, JsonElement compra) =>
        (await cliente.LerAsync($"/api/cartoes/{cartao}/faturas/{compra.GetProperty("fatura").Data("competencia"):yyyy-MM-dd}")).Data("vencimento");

    private static async Task<List<JsonElement>> ItensAsync(Cliente cliente, string consulta)
    {
        var itens = new List<JsonElement>();
        string? cursor = null;
        do
        {
            var pagina = await cliente.LerAsync($"/api/relatorios/itens?{consulta}&limite=1&cursor={cursor}");
            itens.AddRange(pagina.GetProperty("itens").EnumerateArray());
            cursor = pagina.GetProperty("proximo").GetString();
        }
        while (cursor is not null);
        return itens;
    }

    private async Task<(Cliente Cliente, Guid Banco, Guid Cartao)> PrepararAsync()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var banco = await cliente.CriarContaAsync("Banco", 100_000);
        var cartao = await cliente.CriarAsync("cartoes", new
        {
            nome = "Cartão", diaVencimento = Hoje.AddDays(20).Day, diasFechamento = 7, limiteCentavos = 100_000, contaPagamentoId = banco,
        });
        return (cliente, banco, Cliente.Id(cartao));
    }
}
