using System.Net;
using System.Text.Json;
using Dominio.Negocios;

namespace Api.Tests;

public sealed class NegocioTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private static readonly DateOnly Hoje = Lancar.Hoje;
    private static readonly DateOnly Inicio = new(Hoje.Year, Hoje.Month, 1);

    [Fact]
    public async Task DreHerdaOGrupoEFechaNoResultado()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("Banco");
        var vendas = await CategoriaAsync(cliente, "Vendas", "receita");
        var impostos = await CategoriaAsync(cliente, "Impostos", "despesa");
        var simples = await CategoriaAsync(cliente, "Simples", "despesa", impostos);
        var aluguel = await CategoriaAsync(cliente, "Aluguel", "despesa");
        var aporte = await CategoriaAsync(cliente, "Aporte", "receita");
        await ClassificarAsync(cliente, impostos, new { grupoDre = "deducoesReceita" });
        await ClassificarAsync(cliente, aporte, new { grupoDre = "foraDoResultado" });
        foreach (var (valor, categoria) in new[] { (100_000L, vendas), (-10_000L, simples), (-30_000L, aluguel), (500_000L, aporte) })
        {
            await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(valor, categoria), Inicio, Inicio));
        }

        var dre = await cliente.LerAsync($"/api/negocio/dre?de={Inicio:yyyy-MM-dd}&ate={Hoje:yyyy-MM-dd}");

        Assert.Equal(90_000, Linha(dre, "Receita líquida"));
        Assert.Equal(90_000, Linha(dre, "Lucro bruto"));
        Assert.Equal(60_000, Linha(dre, "Resultado líquido"));
        Assert.Equal(500_000, Linha(dre, "Fora do resultado"));
        Assert.Equal(-10_000, Linha(dre, "Simples"));
        var indicadores = await cliente.LerAsync($"/api/negocio/indicadores?de={Inicio:yyyy-MM-dd}&ate={Hoje:yyyy-MM-dd}");
        Assert.Equal(6_667, indicadores.GetProperty("margemLiquida").GetInt32());
        Assert.Equal(JsonValueKind.Null, indicadores.GetProperty("crescimentoReceita").ValueKind);
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, $"/api/negocio/categorias/{vendas}", null, new { grupoDre = "custos" }),
            HttpStatusCode.BadRequest,
            "grupo_invalido");
    }

    [Fact]
    public async Task DfcSeparaAtividadesEConfereComOSaldo()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var banco = await cliente.CriarContaAsync("Banco", 50_000);
        var corretora = Cliente.Id(await cliente.CriarAsync("contas", new { nome = "Corretora", tipo = "investimento" }));
        var vendas = await CategoriaAsync(cliente, "Vendas", "receita");
        var emprestimo = await CategoriaAsync(cliente, "Empréstimo", "receita");
        await ClassificarAsync(cliente, emprestimo, new { atividade = "financiamento" });
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(7_000, vendas), Inicio.AddDays(-1), Inicio.AddDays(-1)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(10_000, vendas), Inicio, Inicio));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(90_000, emprestimo), Inicio, Inicio));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Item(1_000, vendas), Inicio));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(banco, Lancar.Para(corretora, -40_000, 40_000), Inicio, Inicio));

        var dfc = await cliente.LerAsync($"/api/negocio/dfc?de={Inicio:yyyy-MM-dd}&ate={Hoje:yyyy-MM-dd}");

        Assert.Equal([10_000, -40_000, 90_000], dfc.GetProperty("grupos").EnumerateArray().Select(g => g.GetProperty("totalCentavos").GetInt64()));
        Assert.Equal(57_000, dfc.GetProperty("saldoInicialCentavos").GetInt64());
        Assert.Equal((await cliente.SaldoAsync(banco)).Confirmado, dfc.GetProperty("saldoFinalCentavos").GetInt64());
    }

    [Fact]
    public async Task PropostaViraVendaParceladaEAcompanhaORecebimento()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("Banco");
        var contato = Cliente.Id(await cliente.CriarAsync("contatos", new { nome = "Cliente", tipo = "cliente" }));
        var proposta = await cliente.CriarAsync("propostas", Proposta(contato));

        Assert.Equal(1, proposta.GetProperty("numero").GetInt32());
        Assert.Equal(30_000, proposta.GetProperty("totalCentavos").GetInt64());
        var enviada = await cliente.AgirAsync(proposta, "propostas", "situacao", new { situacao = "enviada" });
        var vendida = await cliente.AgirAsync(
            enviada, "propostas", "vender", new { contaId = conta, primeiroVencimento = Hoje, parcelas = 3 });

        Assert.Equal("vendida", vendida.Texto("situacao"));
        var parcelas = await cliente.TodosAsync();
        Assert.Equal(3, parcelas.Count);
        Assert.Equal(30_000, parcelas.Sum(p => p.Valor()));
        await cliente.AgirAsync(parcelas.OrderBy(p => p.Data()).First(), "lancamentos", "confirmar", new { dataEfetiva = Hoje });
        var recebimento = (await cliente.LerAsync($"/api/propostas/{Cliente.Id(vendida)}")).GetProperty("recebimento");
        Assert.Equal(1, recebimento.GetProperty("parcelasRecebidas").GetInt32());
        Assert.Equal(10_000, recebimento.GetProperty("recebidoCentavos").GetInt64());
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, $"/api/propostas/{Cliente.Id(vendida)}", Cliente.Rev(vendida), Proposta(contato)),
            HttpStatusCode.Conflict,
            "proposta_vendida");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/contatos/{contato}", 1), HttpStatusCode.PreconditionFailed);

        foreach (var resta in await cliente.TodosAsync())
        {
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/lancamentos/{Cliente.Id(resta)}", Cliente.Rev(resta));
        }

        Assert.Empty(await cliente.TodosAsync());
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, $"/api/propostas/{Cliente.Id(vendida)}", Cliente.Rev(vendida), Proposta(contato)),
            HttpStatusCode.OK);
    }

    [Fact]
    public async Task NegocioIsolaOsEspacos()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var contato = Cliente.Id(await dono.CriarAsync("contatos", new { nome = "Cliente", tipo = "cliente" }));
        var categoria = await CategoriaAsync(dono, "Vendas", "receita");
        var conta = await dono.CriarContaAsync("Banco");
        var proposta = await dono.CriarAsync("propostas", Proposta(contato));
        var cenario = await dono.CriarAsync("cenarios", new { nome = "Otimista", mesesBase = 3 });
        var outro = await servidor.NovoCliente().CadastrarAsync();
        var contaDoOutro = await outro.CriarContaAsync("Banco");

        await Cliente.ExigirAsync(await outro.PostAsync("/api/propostas", Proposta(contato)), HttpStatusCode.BadRequest, "referencia_invalida");
        var id = Cliente.Id(proposta);
        foreach (var resposta in new[]
        {
            await outro.Http.GetAsync($"/api/propostas/{id}"),
            await outro.EnviarAsync(HttpMethod.Post, $"/api/propostas/{id}/situacao", 1, new { situacao = "enviada" }),
            await outro.EnviarAsync(HttpMethod.Post, $"/api/propostas/{id}/vender", 1, new { contaId = contaDoOutro, primeiroVencimento = Hoje }),
            await outro.EnviarAsync(HttpMethod.Delete, $"/api/propostas/{id}", 1),
            await outro.Http.GetAsync($"/api/cenarios/{Cliente.Id(cenario)}"),
            await outro.Http.GetAsync($"/api/cenarios/{Cliente.Id(cenario)}/projecao"),
            await outro.EnviarAsync(HttpMethod.Put, $"/api/negocio/categorias/{categoria}", null, new { codigoContabil = "1" }),
            await outro.EnviarAsync(HttpMethod.Put, $"/api/negocio/contas/{conta}", null, new { codigoContabil = "1" }),
        })
        {
            await Cliente.ExigirAsync(resposta, HttpStatusCode.NotFound);
        }

        Assert.Equal(0, (await outro.LerAsync("/api/propostas")).GetProperty("itens").GetArrayLength());
        Assert.Equal(0, (await outro.LerAsync("/api/negocio/classificacao")).GetProperty("categorias").GetArrayLength());
        await Cliente.ExigirAsync(
            await dono.EnviarAsync(HttpMethod.Post, $"/api/propostas/{id}/vender", Cliente.Rev(proposta), new { contaId = contaDoOutro, primeiroVencimento = Hoje }),
            HttpStatusCode.BadRequest,
            "conta_invalida");
    }

    [Fact]
    public async Task ArquivoContabilExigeODeParaCompleto()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("Banco");
        var aluguel = await CategoriaAsync(cliente, "Aluguel", "despesa");
        await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-12_345, aluguel), Inicio, Inicio, descricao: "Aluguel do mês"));
        var rota = $"/api/negocio/contabil/exportar?formato=csv&de={Inicio:yyyy-MM-dd}&ate={Hoje:yyyy-MM-dd}";

        await Cliente.ExigirAsync(await cliente.Http.GetAsync(rota), HttpStatusCode.Conflict, "conta_contabil_faltando");
        await ClassificarAsync(cliente, aluguel, new { codigoContabil = "4.1.01" });
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, $"/api/negocio/contas/{conta}", null, new { codigoContabil = "1.1.02" }), HttpStatusCode.NoContent);

        Assert.Contains($"{Inicio:dd/MM/yyyy};4.1.01;1.1.02;123,45;Aluguel do mês", await cliente.Http.GetStringAsync(rota));
    }

    [Fact]
    public async Task ConsultaDesligadaNaoQuebraOCadastro()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        await Cliente.ExigirAsync(
            await cliente.Http.GetAsync("/api/consultas/cnpj/00000000000191"), HttpStatusCode.ServiceUnavailable, "consulta_desligada");
        await Cliente.ExigirAsync(await cliente.Http.GetAsync("/api/consultas/cep/123"), HttpStatusCode.BadRequest, "cep_invalido");
    }

    [Fact]
    public void CenarioProjetaAPartirDaMedia()
    {
        var cenario = new Cenario();
        cenario.Definir(3, 1_000, -2_000, 5_000, 1_000);

        var meses = cenario.Projetar(new DateOnly(2026, 1, 1), 100_000, 50_000, -40_000);

        Assert.Equal(12, meses.Count);
        Assert.Equal(new MesProjetado(new DateOnly(2026, 1, 1), 60_000, -33_000, 127_000, 110_000), meses[0]);
        Assert.Equal(100_000 + (12 * 27_000), meses[^1].SaldoCentavos);
    }

    private static object Proposta(Guid contato) => new
    {
        titulo = "Site novo",
        contatoId = contato,
        data = Hoje,
        validaAte = Hoje.AddDays(10),
        itens = new[]
        {
            new { descricao = "Horas", quantidade = "2.5", valorUnitarioCentavos = 10_000 },
            new { descricao = "Domínio", quantidade = "1", valorUnitarioCentavos = 6_000 },
        },
        descontoCentavos = 1_000,
    };

    private static long Linha(JsonElement dre, string nome) =>
        dre.GetProperty("linhas").EnumerateArray().Single(l => l.Texto("nome") == nome).GetProperty("totalCentavos").GetInt64();

    private static async Task<Guid> CategoriaAsync(Cliente cliente, string nome, string tipo, Guid? paiId = null) =>
        Cliente.Id(await cliente.CriarAsync("categorias", new { nome, tipo, paiId }));

    private static async Task ClassificarAsync(Cliente cliente, Guid categoria, object dados) =>
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, $"/api/negocio/categorias/{categoria}", null, dados), HttpStatusCode.NoContent);
}
