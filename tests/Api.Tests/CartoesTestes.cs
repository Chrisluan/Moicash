using System.Net;
using System.Text.Json;

namespace Api.Tests;

public sealed class CartoesTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private static readonly DateOnly Hoje = Lancar.Hoje;

    [Fact]
    public async Task CompraEntraNaFaturaEFechamentoAgendaPagamentoUmaVez()
    {
        var (cliente, banco, cartao) = await PrepararAsync();
        var atual = Atual(cartao);
        var compra = await cliente.CriarAsync("lancamentos", Lancar.Dados(Cliente.Id(cartao), Lancar.Item(-9_000), Hoje, Hoje));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(Cliente.Id(cartao), Lancar.Item(-1_000)));
        Assert.Equal(atual, compra.GetProperty("fatura").Data("competencia"));

        var rota = Rota(cartao, atual);
        await Cliente.ExigirAsync(
            await cliente.PostAsync($"{rota}/fechar", new { valorCentavos = 9_999 }), HttpStatusCode.Conflict, "valor_divergente");
        await FecharAsync(cliente, cartao, atual, 10_000, true);
        var fechada = await cliente.LerAsync(rota);
        Assert.Equal("fechada", fechada.Texto("estado"));
        Assert.Equal(10_000, fechada.GetProperty("agendadoCentavos").GetInt64());
        Assert.Equal(0, fechada.GetProperty("restanteCentavos").GetInt64());
        Assert.All(await cliente.TodosAsync($"contaId={Cliente.Id(cartao)}&tipo=despesa"), l => Assert.Equal("confirmado", l.Texto("status")));

        await Cliente.ExigirAsync(await cliente.PostAsync($"{rota}/reabrir"), HttpStatusCode.OK);
        await FecharAsync(cliente, cartao, atual, 10_000, true);
        var pagamento = Assert.Single(await cliente.TodosAsync("tipo=transferencia"));
        Assert.Equal(banco, pagamento.GetProperty("contaId").GetGuid());
        Assert.Equal(fechada.Data("vencimento"), pagamento.Data());
    }

    [Fact]
    public async Task FaturaFechadaRecusaMudancasEAceitaPagamentoParcial()
    {
        var (cliente, banco, cartao) = await PrepararAsync();
        var id = Cliente.Id(cartao);
        var atual = Atual(cartao);
        var compra = await cliente.CriarAsync("lancamentos", Lancar.Dados(id, Lancar.Item(-10_000), Hoje, Hoje));
        await FecharAsync(cliente, cartao, atual, 10_000);
        var rota = $"/api/lancamentos/{Cliente.Id(compra)}";
        compra = await cliente.LerAsync(rota);

        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, rota, Cliente.Rev(compra), Lancar.Dados(id, Lancar.Item(-1), Hoje, Hoje)),
            HttpStatusCode.Conflict,
            "fatura_fechada");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, rota, Cliente.Rev(compra)), HttpStatusCode.Conflict, "fatura_fechada");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Post, $"{rota}/desconfirmar", Cliente.Rev(compra)), HttpStatusCode.Conflict, "fatura_fechada");
        await Cliente.ExigirAsync(
            await cliente.PostAsync("/api/lancamentos/lote", new { acao = "excluir", alvos = new[] { new { id = Cliente.Id(compra), rev = Cliente.Rev(compra) } } }),
            HttpStatusCode.Conflict,
            "fatura_fechada");
        await Cliente.ExigirAsync(
            await cliente.PostAsync("/api/lancamentos", Com(Lancar.Dados(id, Lancar.Item(-1)), atual)), HttpStatusCode.Conflict, "fatura_fechada");

        await cliente.CriarAsync("lancamentos", Com(Lancar.Dados(banco, Lancar.Para(id, -4_000), Hoje, Hoje), atual));
        var nova = await cliente.CriarAsync("lancamentos", Lancar.Dados(id, Lancar.Item(-500), Hoje, Hoje));
        Assert.Equal(atual.AddMonths(1), nova.GetProperty("fatura").Data("competencia"));
        Assert.Equal(6_000, (await cliente.LerAsync(Rota(cartao, atual))).GetProperty("restanteCentavos").GetInt64());
        var seguinte = await cliente.LerAsync(Rota(cartao, atual.AddMonths(1)));
        Assert.Equal(6_000, seguinte.GetProperty("saldoAnteriorCentavos").GetInt64());
        Assert.Equal(6_500, seguinte.GetProperty("totalCentavos").GetInt64());
        Assert.Equal((-6_500, -6_500), await cliente.SaldoAsync(id, Hoje));
    }

    [Fact]
    public async Task ParceladaOcupaLimiteTotalEFixaFuturaNao()
    {
        var (cliente, _, cartao) = await PrepararAsync();
        var id = Cliente.Id(cartao);
        await cliente.CriarAsync("lancamentos", Lancar.Dados(id, Lancar.Item(-30_000), recorrencia: new { tipo = "parcelada", frequencia = "mensal", parcelas = 3 }));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(id, Lancar.Item(-1_000), recorrencia: new { tipo = "fixa", frequencia = "mensal" }));

        var situacao = (await cliente.LerAsync($"/api/cartoes/{id}")).GetProperty("situacao");
        Assert.Equal(31_000, situacao.GetProperty("emAbertoCentavos").GetInt64());
        Assert.Equal(69_000, situacao.GetProperty("disponivelCentavos").GetInt64());
        Assert.Equal(11_000, situacao.GetProperty("faturaAtual").GetProperty("totalCentavos").GetInt64());
        var parcelas = (await cliente.TodosAsync("busca=Teste")).Where(l => l.GetProperty("serie").Texto("tipo") == "parcelada");
        Assert.Equal(
            Enumerable.Range(0, 3).Select(i => Atual(cartao).AddMonths(i)),
            parcelas.OrderBy(p => p.Data()).Select(p => p.GetProperty("fatura").Data("competencia")));

        var mensal = await AlterarAsync(cliente, await cliente.LerAsync($"/api/cartoes/{id}"), new { nome = "Cartão", diaVencimento = Vencimento, diasFechamento = 7, tipoLimite = "mensal", limiteCentavos = 100_000 });
        Assert.Equal(89_000, mensal.GetProperty("situacao").GetProperty("disponivelCentavos").GetInt64());
    }

    [Fact]
    public async Task FaturaApareceNaContaDePagamentoSemMudarOTotal()
    {
        var (cliente, banco, cartao) = await PrepararAsync();
        var id = Cliente.Id(cartao);
        await cliente.CriarAsync("lancamentos", Lancar.Dados(id, Lancar.Item(-20_000), Hoje, Hoje));
        var fatura = await cliente.LerAsync(Rota(cartao, Atual(cartao)));
        var vencimento = fatura.Data("vencimento");

        Assert.Equal((100_000, 80_000), await cliente.SaldoAsync(banco, vencimento));
        Assert.Equal((-20_000, 0), await cliente.SaldoAsync(id, vencimento));
        Assert.Equal((100_000, 100_000), await cliente.SaldoAsync(banco, vencimento.AddDays(-1)));
        var total = (await cliente.LerAsync($"/api/contas/saldos?ate={vencimento:yyyy-MM-dd}")).GetProperty("totais")[0];
        Assert.Equal(80_000, total.GetProperty("projetadoCentavos").GetInt64());

        var extrato = await cliente.LerAsync($"/api/contas/{banco}/extrato?de={Hoje:yyyy-MM-dd}&ate={vencimento:yyyy-MM-dd}");
        var linha = Assert.Single(extrato.GetProperty("itens").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, linha.GetProperty("lancamentoId").ValueKind);
        Assert.Equal(-20_000, linha.Valor());
        Assert.Equal(80_000, linha.GetProperty("saldoProjetadoCentavos").GetInt64());
        var depois = await cliente.LerAsync($"/api/contas/{banco}/extrato?de={vencimento.AddDays(1):yyyy-MM-dd}&ate={vencimento.AddDays(9):yyyy-MM-dd}");
        Assert.Equal(80_000, depois.GetProperty("saldoAnteriorProjetadoCentavos").GetInt64());

        await cliente.CriarAsync("lancamentos", Com(Lancar.Dados(banco, Lancar.Para(id, -20_000), vencimento), Atual(cartao)));
        Assert.Equal((100_000, 80_000), await cliente.SaldoAsync(banco, vencimento));
    }

    [Fact]
    public async Task MoverDeFaturaPersisteAoConfirmarEVoltaAoAutomatico()
    {
        var (cliente, _, cartao) = await PrepararAsync();
        var id = Cliente.Id(cartao);
        var seguinte = Atual(cartao).AddMonths(1);
        var compra = await cliente.CriarAsync("lancamentos", Com(Lancar.Dados(id, Lancar.Item(-100)), seguinte));
        compra = await cliente.AgirAsync(compra, "lancamentos", "confirmar", new { });
        Assert.Equal(seguinte, compra.GetProperty("fatura").Data("competencia"));
        Assert.True(compra.GetProperty("fatura").GetProperty("escolhida").GetBoolean());

        var resposta = await cliente.EnviarAsync(
            HttpMethod.Put, $"/api/lancamentos/{Cliente.Id(compra)}", Cliente.Rev(compra), Lancar.Dados(id, Lancar.Item(-100), Hoje, Hoje));
        Assert.Equal(Atual(cartao), (await Cliente.CorpoAsync(resposta)).GetProperty("fatura").Data("competencia"));
        await Cliente.ExigirAsync(
            await cliente.PostAsync("/api/lancamentos", Com(Lancar.Dados(id, Lancar.Item(-1)), seguinte.AddYears(5))),
            HttpStatusCode.BadRequest,
            "fatura_distante");
    }

    [Fact]
    public async Task ParceladaAntigaComecaNaPrimeiraAbertaSemAcumular()
    {
        var (cliente, _, cartao) = await PrepararAsync();
        await cliente.CriarAsync("lancamentos", Lancar.Dados(
            Cliente.Id(cartao), Lancar.Item(-300), Hoje.AddMonths(-5), recorrencia: new { tipo = "parcelada", frequencia = "mensal", parcelas = 3 }));
        var faturas = (await cliente.TodosAsync()).OrderBy(l => l.Data()).Select(l => l.GetProperty("fatura").Data("competencia"));
        Assert.Equal(Enumerable.Range(0, 3).Select(i => Atual(cartao).AddMonths(i)), faturas);
    }

    [Fact]
    public async Task FaturasFechamEmOrdemEPagamentoPendenteBloqueiaASeguinte()
    {
        var (cliente, banco, cartao) = await PrepararAsync(Hoje.AddMonths(-3), 700);
        var id = Cliente.Id(cartao);
        var lista = (await cliente.LerAsync($"/api/cartoes/{id}/faturas")).GetProperty("itens").EnumerateArray().ToList();
        var (primeira, segunda) = (lista[0].Data("competencia"), lista[1].Data("competencia"));
        Assert.Equal(Atual(cartao), lista[^1].Data("competencia"));
        Assert.True(lista[0].GetProperty("podeFechar").GetBoolean());
        await Cliente.ExigirAsync(
            await cliente.PostAsync($"{Rota(cartao, segunda)}/fechar", new { valorCentavos = 700 }), HttpStatusCode.Conflict, "fatura_fora_de_ordem");

        await FecharAsync(cliente, cartao, primeira, 700, true);
        await Cliente.ExigirAsync(
            await cliente.PostAsync($"{Rota(cartao, segunda)}/fechar", new { valorCentavos = 0 }), HttpStatusCode.Conflict, "pagamento_pendente");
        var pagamento = Assert.Single(await cliente.TodosAsync($"contaId={banco}"));
        await cliente.AgirAsync(pagamento, "lancamentos", "confirmar", new { });
        await FecharAsync(cliente, cartao, segunda, 0);
        await Cliente.ExigirAsync(await cliente.PostAsync($"{Rota(cartao, primeira)}/reabrir"), HttpStatusCode.Conflict, "fatura_fora_de_ordem");
        pagamento = await cliente.LerAsync($"/api/lancamentos/{Cliente.Id(pagamento)}");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/lancamentos/{Cliente.Id(pagamento)}", Cliente.Rev(pagamento)),
            HttpStatusCode.Conflict,
            "fatura_fechada");
        await Cliente.ExigirAsync(await cliente.Http.GetAsync(Rota(cartao, primeira.AddMonths(-1))), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MudarOCicloRedistribuiAsComprasAbertas()
    {
        var (cliente, _, cartao) = await PrepararAsync();
        var id = Cliente.Id(cartao);
        var compra = await cliente.CriarAsync("lancamentos", Lancar.Dados(id, Lancar.Item(-100), Hoje, Hoje));
        var diaHoje = Math.Min(Hoje.Day + 1, DateTime.DaysInMonth(Hoje.Year, Hoje.Month));
        var alterado = await AlterarAsync(cliente, await cliente.LerAsync($"/api/cartoes/{id}"), new
        {
            nome = "Cartão", diaVencimento = diaHoje, diasFechamento = 1, tipoLimite = "indefinido",
        });
        compra = await cliente.LerAsync($"/api/lancamentos/{Cliente.Id(compra)}");
        Assert.Equal(Atual(alterado), compra.GetProperty("fatura").Data("competencia"));
        Assert.Equal(JsonValueKind.Null, alterado.GetProperty("situacao").GetProperty("disponivelCentavos").ValueKind);
    }

    [Fact]
    public async Task CadastroDeCartaoValidaEProtege()
    {
        var (cliente, banco, cartao) = await PrepararAsync();
        var id = Cliente.Id(cartao);
        var euro = await cliente.CriarContaAsync("Euro", 0, "EUR");
        foreach (var (dados, codigo) in new (object, string)[]
        {
            (new { nome = "A", diaVencimento = 32, diasFechamento = 7, limiteCentavos = 1 }, "vencimento_invalido"),
            (new { nome = "A", diaVencimento = 10, diasFechamento = 0, limiteCentavos = 1 }, "fechamento_invalido"),
            (new { nome = "A", diaVencimento = 10, diasFechamento = 7 }, "limite_invalido"),
            (new { nome = "A", diaVencimento = 10, diasFechamento = 7, limiteCentavos = 1, contaPagamentoId = euro }, "conta_pagamento_invalida"),
            (new { nome = "A", diaVencimento = 10, diasFechamento = 7, limiteCentavos = 1, contaPagamentoId = id }, "conta_pagamento_invalida"),
            (new { nome = "A", diaVencimento = 10, diasFechamento = 7, limiteCentavos = 1, contaPagamentoId = Guid.NewGuid() }, "referencia_invalida"),
            (new { nome = "A", diaVencimento = 10, diasFechamento = 7, limiteCentavos = 1, primeiraFatura = Hoje.AddYears(9) }, "primeira_fatura_invalida"),
        })
        {
            await Cliente.ExigirAsync(await cliente.PostAsync("/api/cartoes", dados), HttpStatusCode.BadRequest, codigo);
        }

        var outro = await cliente.CriarAsync("cartoes", new { nome = "Outro", diaVencimento = 10, diasFechamento = 7, tipoLimite = "indefinido" });
        await Cliente.ExigirAsync(
            await cliente.PostAsync("/api/lancamentos", Lancar.Dados(id, Lancar.Para(Cliente.Id(outro), -1))), HttpStatusCode.BadRequest, "cartoes_demais");
        await Cliente.ExigirAsync(
            await cliente.PostAsync("/api/lancamentos", Com(Lancar.Dados(banco, Lancar.Item(-1)), Hoje)), HttpStatusCode.BadRequest, "fatura_sem_cartao");
        var conta = await cliente.LerAsync($"/api/contas/{id}");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/contas/{id}", Cliente.Rev(conta)), HttpStatusCode.Conflict, "conta_de_cartao");
        var pagadora = await cliente.LerAsync($"/api/contas/{banco}");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/contas/{banco}", Cliente.Rev(pagadora)), HttpStatusCode.Conflict, "em_uso");

        await cliente.CriarAsync("lancamentos", Lancar.Dados(id, Lancar.Item(-1)));
        cartao = await cliente.LerAsync($"/api/cartoes/{id}");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/cartoes/{id}", Cliente.Rev(cartao)), HttpStatusCode.Conflict, "em_uso");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/cartoes/{Cliente.Id(outro)}", Cliente.Rev(outro)), HttpStatusCode.NoContent);
        Assert.Equal(1, (await cliente.LerAsync("/api/cartoes")).GetProperty("itens").GetArrayLength());
    }

    [Fact]
    public async Task EstornoDePagamentoVoltaParaAMesmaFatura()
    {
        var (cliente, banco, cartao) = await PrepararAsync();
        var id = Cliente.Id(cartao);
        var atual = Atual(cartao);
        await cliente.CriarAsync("lancamentos", Lancar.Dados(id, Lancar.Item(-1_000), Hoje, Hoje));
        await FecharAsync(cliente, cartao, atual, 1_000);
        var pagamento = await cliente.CriarAsync("lancamentos", Com(Lancar.Dados(banco, Lancar.Para(id, -1_000), Hoje, Hoje), atual));
        Assert.Equal(0, (await cliente.LerAsync(Rota(cartao, atual))).GetProperty("restanteCentavos").GetInt64());
        await cliente.AgirAsync(pagamento, "lancamentos", "estornar", new { });
        Assert.Equal(1_000, (await cliente.LerAsync(Rota(cartao, atual))).GetProperty("restanteCentavos").GetInt64());
    }

    [Fact]
    public async Task FaturasDoPeriodoSeguemOVencimentoEOAcesso()
    {
        var (dono, _, cartao) = await PrepararAsync();
        var (intruso, _, _) = await PrepararAsync();
        var id = Cliente.Id(cartao);
        await dono.CriarAsync("lancamentos", Lancar.Dados(id, Lancar.Item(-7_700)));
        var visivel = await dono.CriarContaAsync("Visível");
        var restrito = await dono.RestringirAsync(servidor, new { lancamentos = "leitura" }, new() { [visivel] = "leitura" });
        var semModulo = await dono.RestringirAsync(servidor, new { cadastros = "leitura" }, new() { [id] = "leitura" });
        var mes = Atual(cartao);

        var fatura = Assert.Single(await DoMesAsync(dono, mes));
        Assert.Equal((id, mes), (fatura.GetProperty("cartaoId").GetGuid(), fatura.Data("competencia")));
        Assert.Equal(7_700, fatura.GetProperty("totalCentavos").GetInt64());
        Assert.Equal(mes.AddMonths(2), Assert.Single(await DoMesAsync(dono, mes.AddMonths(2))).Data("competencia"));
        Assert.Empty(await DoMesAsync(dono, mes.AddYears(-3)));
        Assert.All(await DoMesAsync(intruso, mes), f => Assert.NotEqual(id, f.GetProperty("cartaoId").GetGuid()));
        Assert.Empty(await DoMesAsync(restrito, mes));
        await Cliente.ExigirAsync(await semModulo.Http.GetAsync(RotaDoMes(mes)), HttpStatusCode.Forbidden);
        await Cliente.ExigirAsync(
            await dono.Http.GetAsync("/api/cartoes/faturas?de=2026-02-01&ate=2026-01-01"), HttpStatusCode.BadRequest, "periodo_invalido");

        static string RotaDoMes(DateOnly mes) => $"/api/cartoes/faturas?de={mes:yyyy-MM-dd}&ate={mes.AddMonths(1).AddDays(-1):yyyy-MM-dd}";
        static async Task<List<JsonElement>> DoMesAsync(Cliente cliente, DateOnly mes) =>
            (await cliente.LerAsync(RotaDoMes(mes))).EnumerateArray().ToList();
    }

    [Fact]
    public async Task OutroTenantNaoAlcancaCartoesNemFaturas()
    {
        var (a, _, cartao) = await PrepararAsync();
        var (b, bancoB, cartaoB) = await PrepararAsync();
        var id = Cliente.Id(cartao);
        var compra = await a.CriarAsync("lancamentos", Lancar.Dados(id, Lancar.Item(-77)));
        var dados = new { nome = "X", diaVencimento = 10, diasFechamento = 7, tipoLimite = "indefinido" };
        var rota = $"/api/cartoes/{id}";
        var fatura = Rota(cartao, Atual(cartao));

        foreach (var leitura in new[] { rota, $"{rota}/faturas", fatura })
        {
            await Cliente.ExigirAsync(await b.Http.GetAsync(leitura), HttpStatusCode.NotFound);
        }

        await Cliente.ExigirAsync(await b.EnviarAsync(HttpMethod.Put, rota, Cliente.Rev(cartao), dados), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await b.EnviarAsync(HttpMethod.Delete, rota, Cliente.Rev(cartao)), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await b.PostAsync($"{fatura}/fechar", new { valorCentavos = 77 }), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await b.PostAsync($"{fatura}/reabrir"), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(
            await b.PostAsync("/api/lancamentos", Lancar.Dados(bancoB, Lancar.Para(id, -1))), HttpStatusCode.BadRequest, "referencia_invalida");
        await Cliente.ExigirAsync(
            await a.PostAsync("/api/cartoes", new { nome = "X", diaVencimento = 10, diasFechamento = 7, limiteCentavos = 1, contaPagamentoId = bancoB }),
            HttpStatusCode.BadRequest,
            "referencia_invalida");
        Assert.Empty(await b.TodosAsync($"faturaId={compra.GetProperty("fatura").GetProperty("id").GetGuid()}"));
        Assert.Equal(Cliente.Id(cartaoB), Cliente.Id(Assert.Single((await b.LerAsync("/api/cartoes")).GetProperty("itens").EnumerateArray())));
        Assert.DoesNotContain(id.ToString(), (await b.LerAsync("/api/sync")).GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SyncEntregaCartaoEFaturaSomenteLeitura()
    {
        var (cliente, _, cartao) = await PrepararAsync();
        await cliente.CriarAsync("lancamentos", Lancar.Dados(Cliente.Id(cartao), Lancar.Item(-1)));
        var entidades = (await cliente.LerAsync("/api/sync")).GetProperty("mudancas").EnumerateArray().Select(m => m.Texto("entidade")).ToList();
        Assert.Contains("cartao", entidades);
        Assert.Contains("fatura", entidades);
        var resultado = await cliente.SincronizarAsync(new { opId = Guid.NewGuid(), entidade = "fatura", id = Guid.NewGuid(), acao = "criar", dados = new { } });
        Assert.Equal("somente_leitura", resultado[0].Texto("codigo"));
    }

    [Fact]
    public async Task PermissaoPorContaEscondeOCartao()
    {
        var (dono, banco, cartao) = await PrepararAsync();
        var convidado = await dono.ConvidarAsync(await servidor.NovoCliente().CadastrarAsync(), "leitor");
        var membro = await dono.MembroAsync(convidado.Email);
        await Cliente.ExigirAsync(
            await dono.EnviarAsync(HttpMethod.Put, $"/api/membros/{Cliente.Id(membro)}", Cliente.Rev(membro), new
            {
                papel = "personalizado",
                permissoes = new { lancamentos = "escrita", cadastros = "escrita" },
                contas = new Dictionary<Guid, string> { [banco] = "escrita" },
            }),
            HttpStatusCode.OK);

        Assert.Empty((await convidado.LerAsync("/api/cartoes")).GetProperty("itens").EnumerateArray());
        await Cliente.ExigirAsync(await convidado.Http.GetAsync(Rota(cartao, Atual(cartao))), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(
            await convidado.PostAsync("/api/cartoes", new { nome = "X", diaVencimento = 10, diasFechamento = 7, tipoLimite = "indefinido" }),
            HttpStatusCode.Forbidden);
    }

    private static int Vencimento => Hoje.AddDays(20).Day;

    private static DateOnly Atual(JsonElement cartao) =>
        cartao.GetProperty("situacao").GetProperty("faturaAtual").Data("competencia");

    private static string Rota(JsonElement cartao, DateOnly competencia) =>
        $"/api/cartoes/{Cliente.Id(cartao)}/faturas/{competencia:yyyy-MM-dd}";

    private static Dictionary<string, JsonElement> Com(object dados, DateOnly fatura)
    {
        var campos = JsonSerializer.SerializeToElement(dados).EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
        campos["fatura"] = JsonSerializer.SerializeToElement(fatura);
        return campos;
    }

    private static async Task FecharAsync(Cliente cliente, JsonElement cartao, DateOnly competencia, long valorCentavos, bool agendarPagamento = false) =>
        await Cliente.ExigirAsync(
            await cliente.PostAsync($"{Rota(cartao, competencia)}/fechar", new { valorCentavos, agendarPagamento }), HttpStatusCode.OK);

    private static async Task<JsonElement> AlterarAsync(Cliente cliente, JsonElement cartao, object dados)
    {
        var resposta = await cliente.EnviarAsync(HttpMethod.Put, $"/api/cartoes/{Cliente.Id(cartao)}", Cliente.Rev(cartao), dados);
        await Cliente.ExigirAsync(resposta, HttpStatusCode.OK);
        return await Cliente.CorpoAsync(resposta);
    }

    private async Task<(Cliente Cliente, Guid Banco, JsonElement Cartao)> PrepararAsync(DateOnly? primeiraFatura = null, long saldoAnteriorCentavos = 0)
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var banco = await cliente.CriarContaAsync("Banco", 100_000);
        var cartao = await cliente.CriarAsync("cartoes", new
        {
            nome = "Cartão",
            diaVencimento = Vencimento,
            diasFechamento = 7,
            limiteCentavos = 100_000,
            contaPagamentoId = banco,
            primeiraFatura,
            saldoAnteriorCentavos,
        });
        return (cliente, banco, cartao);
    }
}
