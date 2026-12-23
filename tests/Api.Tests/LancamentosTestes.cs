using System.Net;
using System.Text.Json;
using Api.Features.Lancamentos;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests;

public sealed class LancamentosTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private static readonly DateOnly Hoje = Lancar.Hoje;

    [Fact]
    public async Task SaldosSomamCabecalhosEDestinos()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var a = await cliente.CriarContaAsync("A", 10_000);
        var b = await cliente.CriarContaAsync("B", 500);
        await cliente.CriarAsync("lancamentos", Lancar.Dados(a, Lancar.Item(3_000), Hoje, Hoje));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(a, Lancar.Para(b, -2_000), Hoje, Hoje));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(a, Lancar.Item(-700), Hoje.AddDays(-3)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(a, Lancar.Item(-900), Hoje.AddDays(40)));

        Assert.Equal((11_000, 10_300), await cliente.SaldoAsync(a, Hoje));
        Assert.Equal((11_000, 9_400), await cliente.SaldoAsync(a, Hoje.AddDays(40)));
        Assert.Equal((2_500, 2_500), await cliente.SaldoAsync(b, Hoje));
        var total = (await cliente.LerAsync($"/api/contas/saldos?ate={Hoje:yyyy-MM-dd}")).GetProperty("totais")[0];
        Assert.Equal(13_500, total.GetProperty("confirmadoCentavos").GetInt64());
    }

    [Fact]
    public async Task ExtratoCorreSaldoEPaginaSemPerderLinhas()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var a = await cliente.CriarContaAsync("A", 1_000);
        var b = await cliente.CriarContaAsync("B");
        await cliente.CriarAsync("lancamentos", Lancar.Dados(a, Lancar.Item(500), Hoje.AddDays(-20), Hoje.AddDays(-20)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(a, Lancar.Item(-100), Hoje.AddDays(-5), Hoje.AddDays(-5)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(b, Lancar.Para(a, -300), Hoje.AddDays(-4), Hoje.AddDays(-4)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(a, Lancar.Item(-50), Hoje.AddDays(-3)));
        await cliente.CriarAsync("lancamentos", Lancar.Dados(a, Lancar.Item(-20), Hoje.AddDays(2)));
        var rota = $"/api/contas/{a}/extrato?de={Hoje.AddDays(-10):yyyy-MM-dd}&ate={Hoje.AddDays(5):yyyy-MM-dd}";

        var inteiro = await cliente.LerAsync(rota);
        var linhas = inteiro.GetProperty("itens").EnumerateArray().ToList();
        var paginadas = new List<JsonElement>();
        string? cursor = null;
        do
        {
            var pagina = await cliente.LerAsync($"{rota}&limite=1&cursor={cursor}");
            paginadas.AddRange(pagina.GetProperty("itens").EnumerateArray());
            cursor = pagina.GetProperty("proximo").GetString();
        }
        while (cursor is not null);

        Assert.Equal(1_500, inteiro.GetProperty("saldoAnteriorConfirmadoCentavos").GetInt64());
        Assert.Equal([1_400, 1_700, 1_700, 1_700], linhas.Select(l => l.GetProperty("saldoConfirmadoCentavos").GetInt64()));
        Assert.Equal([1_400, 1_700, 1_650, 1_630], linhas.Select(l => l.GetProperty("saldoProjetadoCentavos").GetInt64()));
        Assert.Equal(["confirmado", "confirmado", "pendente", "agendado"], linhas.Select(l => l.Texto("status")));
        Assert.Equal(Hoje, linhas[2].Data("data"));
        Assert.Equal(linhas.Select(l => l.GetRawText()), paginadas.Select(l => l.GetRawText()));
    }

    [Fact]
    public async Task ParceladaGeraTodasESomaExata()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("A");
        var id = Guid.CreateVersion7();
        await cliente.CriarAsync("lancamentos", new
        {
            id,
            contaId = conta,
            descricao = "Compra",
            dataPrevista = Hoje,
            dataEfetiva = Hoje,
            itens = new[] { Lancar.Item(-10_000) },
            recorrencia = new { tipo = "parcelada", frequencia = "mensal", parcelas = 3 },
        });

        var parcelas = (await cliente.TodosAsync()).OrderBy(l => l.Data()).ToList();
        Assert.Equal([-3_334, -3_333, -3_333], parcelas.Select(Lancar.Valor));
        Assert.Equal([Hoje, Hoje.AddMonths(1), Hoje.AddMonths(2)], parcelas.Select(l => l.Data()));
        Assert.Equal(id, Cliente.Id(parcelas[0]));
        Assert.Equal("confirmado", parcelas[0].Texto("status"));
        Assert.All(parcelas.Skip(1), l => Assert.Equal(JsonValueKind.Null, l.GetProperty("dataEfetiva").ValueKind));
        Assert.Equal(3, parcelas[2].GetProperty("serie").GetProperty("seq").GetInt32());
        Assert.Equal(3, parcelas[2].GetProperty("serie").GetProperty("parcelas").GetInt32());
    }

    [Fact]
    public async Task FixaEhCompletadaPeloTrabalhoSemDuplicar()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("A");
        await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-100), recorrencia: new { tipo = "fixa", frequencia = "mensal" }));
        var antes = await cliente.TodosAsync();
        Assert.Equal(25, antes.Count);
        await servidor.ExecutarAsync($"""
            USE `{servidor.NomeBanco}`;
            UPDATE recorrencia SET ultima_seq = 20, proxima_data = '{Hoje.AddMonths(20):yyyy-MM-dd}';
            DELETE FROM lancamento_item WHERE lancamento_id IN (SELECT id FROM lancamento WHERE seq > 20);
            DELETE FROM lancamento WHERE seq > 20;
            DELETE FROM trava_trabalho;
            """);

        var completador = servidor.Services.GetRequiredService<CompletadorSeries>();
        var execucoes = await Task.WhenAll(completador.ExecutarAsync(default), completador.ExecutarAsync(default));

        Assert.Single(execucoes, reservou => reservou);
        Assert.Equal(antes.Select(l => l.Data()), (await cliente.TodosAsync()).Select(l => l.Data()));
    }

    [Fact]
    public async Task EditarSeriePreservaConfirmados()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("A");
        var inicio = new DateOnly(Hoje.Year, Hoje.Month, 1).AddMonths(-3);
        await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-100), inicio, recorrencia: new { tipo = "fixa", frequencia = "mensal" }));
        var serie = (await cliente.TodosAsync()).OrderBy(l => l.Data()).ToList();
        var confirmado = await cliente.AgirAsync(serie[2], "lancamentos", "confirmar", new { });

        var editado = await cliente.EnviarAsync(
            HttpMethod.Put,
            $"/api/lancamentos/{Cliente.Id(serie[1])}",
            Cliente.Rev(serie[1]),
            Lancar.Dados(conta, Lancar.Item(-250), inicio.AddMonths(1).AddDays(9), descricao: "Novo", escopo: "esteEProximos"));
        await Cliente.ExigirAsync(editado, HttpStatusCode.OK);

        var depois = (await cliente.TodosAsync()).OrderBy(l => l.GetProperty("serie").GetProperty("seq").GetInt32()).ToList();
        Assert.Equal((-100, inicio), (depois[0].Valor(), depois[0].Data()));
        Assert.Equal((-250, inicio.AddMonths(1).AddDays(9)), (depois[1].Valor(), depois[1].Data()));
        Assert.Equal((-100, inicio.AddMonths(2)), (depois[2].Valor(), depois[2].Data()));
        Assert.All(depois.Skip(3), l => Assert.Equal((-250, 10, "Novo"), (l.Valor(), l.Data().Day, l.Texto("descricao"))));
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/lancamentos/{Cliente.Id(confirmado)}?escopo=todos", Cliente.Rev(confirmado)),
            HttpStatusCode.Conflict, "confirmado_em_serie");

        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/lancamentos/{Cliente.Id(depois[3])}?escopo=esteEProximos", Cliente.Rev(depois[3])),
            HttpStatusCode.NoContent);
        Assert.Equal(3, (await cliente.TodosAsync()).Count);
    }

    [Fact]
    public async Task ConfirmarAjustaValorEConciliarTravaEdicao()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var a = await cliente.CriarContaAsync("A");
        var b = await cliente.CriarContaAsync("B");
        var criado = await cliente.CriarAsync("lancamentos", Lancar.Dados(a, Lancar.Para(b, -100), Hoje.AddDays(-2)));

        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Post, Rota(criado, "conciliar"), Cliente.Rev(criado), new { contaId = b }),
            HttpStatusCode.Conflict, "nao_confirmado");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Post, Rota(criado, "confirmar"), Cliente.Rev(criado), new { dataEfetiva = Hoje.AddDays(1) }),
            HttpStatusCode.BadRequest, "data_futura");
        var confirmado = await cliente.AgirAsync(criado, "lancamentos", "confirmar", new { valorCentavos = -130, dataEfetiva = Hoje });
        Assert.Equal((130, 130), await cliente.SaldoAsync(b));
        await cliente.AgirAsync(confirmado, "lancamentos", "conciliar", new { contaId = b });
        var conciliado = await cliente.LerAsync($"/api/lancamentos/{Cliente.Id(criado)}");
        Assert.True(conciliado.GetProperty("itens")[0].GetProperty("conciliadoDestino").GetBoolean());
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, $"/api/lancamentos/{Cliente.Id(criado)}", Cliente.Rev(conciliado), Lancar.Dados(a, Lancar.Item(-1))),
            HttpStatusCode.Conflict, "conciliado");
        await cliente.AgirAsync(conciliado, "lancamentos", "conciliar", new { contaId = b, conciliado = false });
        var livre = await cliente.LerAsync($"/api/lancamentos/{Cliente.Id(criado)}");
        Assert.Equal("pendente", (await cliente.AgirAsync(livre, "lancamentos", "desconfirmar")).Texto("status"));
    }

    [Fact]
    public async Task EstornoAnulaSaldoEProtegeOriginal()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var a = await cliente.CriarContaAsync("A", 1_000);
        var b = await cliente.CriarContaAsync("B", 1_000);
        var original = await cliente.CriarAsync("lancamentos", Lancar.Dados(a, Lancar.Para(b, -400), Hoje, Hoje));

        var estorno = await cliente.AgirAsync(original, "lancamentos", "estornar", new { });

        Assert.Equal((1_000, 1_000), await cliente.SaldoAsync(a));
        Assert.Equal((1_000, 1_000), await cliente.SaldoAsync(b));
        var atual = await cliente.LerAsync($"/api/lancamentos/{Cliente.Id(original)}");
        Assert.True(atual.GetProperty("estornado").GetBoolean());
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/lancamentos/{Cliente.Id(original)}", Cliente.Rev(atual)),
            HttpStatusCode.Conflict, "possui_estorno");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/lancamentos/{Cliente.Id(estorno)}", Cliente.Rev(estorno)), HttpStatusCode.NoContent);
        Assert.False((await cliente.LerAsync($"/api/lancamentos/{Cliente.Id(original)}")).GetProperty("estornado").GetBoolean());
        Assert.Equal((600, 600), await cliente.SaldoAsync(a));
    }

    [Fact]
    public async Task LoteEhTudoOuNada()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("A");
        var categoria = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "Casa", tipo = "despesa" }));
        var um = await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-1)));
        var dois = await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-2)));
        var receita = await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(3)));

        await Cliente.ExigirAsync(await LoteAsync("editar", new { categoriaId = categoria }, um, receita), HttpStatusCode.BadRequest, "categoria_incompativel");
        Assert.Empty(await cliente.TodosAsync($"categoriaId={categoria}"));
        await Cliente.ExigirAsync(await LoteAsync("editar", new { categoriaId = categoria }, um, dois), HttpStatusCode.NoContent);
        var editados = await cliente.TodosAsync($"categoriaId={categoria}");
        Assert.Equal(2, editados.Count);
        await Cliente.ExigirAsync(await LoteAsync("confirmar", null, [.. editados]), HttpStatusCode.NoContent);
        await Cliente.ExigirAsync(await LoteAsync("excluir", null, [.. await cliente.TodosAsync("status=confirmado")]), HttpStatusCode.NoContent);
        Assert.Single(await cliente.TodosAsync());

        Task<HttpResponseMessage> LoteAsync(string acao, object? edicao, params JsonElement[] alvos) =>
            cliente.PostAsync("/api/lancamentos/lote", new { acao, edicao, alvos = alvos.Select(l => new { id = Cliente.Id(l), rev = Cliente.Rev(l) }) });
    }

    [Fact]
    public async Task FiltrosEReordenacao()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var a = await cliente.CriarContaAsync("A");
        var b = await cliente.CriarContaAsync("B");
        var casa = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "Casa", tipo = "despesa" }));
        var luz = Cliente.Id(await cliente.CriarAsync("categorias", new { nome = "Luz", tipo = "despesa", paiId = casa }));
        var conta = await cliente.CriarAsync("lancamentos", Lancar.Dados(a, Lancar.Item(-1, luz), descricao: "Conta de 100% luz"));
        var pix = await cliente.CriarAsync("lancamentos", Lancar.Dados(a, Lancar.Para(b, -2), descricao: "Pix"));

        Assert.Equal(Cliente.Id(conta), Cliente.Id(Assert.Single(await cliente.TodosAsync($"categoriaId={casa}"))));
        Assert.Equal(Cliente.Id(pix), Cliente.Id(Assert.Single(await cliente.TodosAsync($"contaId={b}"))));
        Assert.Single(await cliente.TodosAsync("tipo=transferencia"));
        Assert.Single(await cliente.TodosAsync("busca=100%25"));
        Assert.Empty(await cliente.TodosAsync("status=pendente"));
        Assert.Empty(await cliente.TodosAsync($"de={Hoje.AddDays(1):yyyy-MM-dd}"));
        await Cliente.ExigirAsync(await cliente.Http.GetAsync("/api/lancamentos?cursor=x"), HttpStatusCode.BadRequest, "cursor_invalido");

        Assert.Equal([Cliente.Id(pix), Cliente.Id(conta)], (await cliente.TodosAsync()).Select(Cliente.Id));
        await Cliente.ExigirAsync(
            await cliente.PostAsync("/api/lancamentos/reordenar", new { ids = new[] { Cliente.Id(pix), Cliente.Id(conta) } }), HttpStatusCode.NoContent);
        Assert.Equal([Cliente.Id(conta), Cliente.Id(pix)], (await cliente.TodosAsync()).Select(Cliente.Id));
    }

    [Fact]
    public async Task EdicaoTrocaItensETagsEAuditaOsItens()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("A");
        var tag = Cliente.Id(await cliente.CriarTagAsync("Um"));
        var criado = await cliente.CriarAsync("lancamentos", new
        {
            contaId = conta, descricao = "Salário", dataPrevista = Hoje, tagIds = new[] { tag }, itens = new[] { Lancar.Item(5_000), Lancar.Item(-450) },
        });
        Assert.Equal(4_550, criado.Valor());

        var resposta = await cliente.EnviarAsync(
            HttpMethod.Put, $"/api/lancamentos/{Cliente.Id(criado)}", Cliente.Rev(criado), Lancar.Dados(conta, Lancar.Item(5_100), descricao: "Salário"));
        await Cliente.ExigirAsync(resposta, HttpStatusCode.OK);
        var editado = await Cliente.CorpoAsync(resposta);

        Assert.Equal(5_100, editado.Valor());
        Assert.Equal(1, editado.GetProperty("itens").GetArrayLength());
        Assert.Equal(0, editado.GetProperty("tagIds").GetArrayLength());
        Assert.Equal((0, 5_100), await cliente.SaldoAsync(conta));
        var auditoria = (await cliente.LerAsync("/api/auditoria")).GetProperty("itens").EnumerateArray().ToList();
        Assert.Contains(auditoria, r => r.Texto("entidade") == "lancamento_item" && r.Texto("acao") == "excluir");
        Assert.DoesNotContain(auditoria, r => r.Texto("acao") == "editar" && r.GetProperty("depois").GetRawText().Length < 5);
    }

    [Fact]
    public async Task MoedasDiferentesGuardamOsDoisValores()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var real = await cliente.CriarContaAsync("Real", 100_000);
        var dolar = await cliente.CriarContaAsync("Dólar", 0, "USD");

        await Cliente.ExigirAsync(
            await cliente.PostAsync("/api/lancamentos", Lancar.Dados(real, Lancar.Para(dolar, -54_000))), HttpStatusCode.BadRequest, "valor_destino_ausente");
        await cliente.CriarAsync("lancamentos", Lancar.Dados(real, Lancar.Para(dolar, -54_000, 10_000), Hoje, Hoje));

        Assert.Equal((46_000, 46_000), await cliente.SaldoAsync(real));
        Assert.Equal((10_000, 10_000), await cliente.SaldoAsync(dolar));
        Assert.Equal(2, (await cliente.LerAsync("/api/contas/saldos")).GetProperty("totais").GetArrayLength());
    }

    [Fact]
    public async Task SyncCriaEditaExcluiEConflita()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("A");
        var id = Guid.CreateVersion7();
        var criar = Operacao("criar", null, Lancar.Dados(conta, Lancar.Item(-100), descricao: "Offline"));

        var criada = (await cliente.SincronizarAsync(criar))[0];
        Assert.Equal(criada.GetRawText(), (await cliente.SincronizarAsync(criar))[0].GetRawText());
        var rev = Cliente.Rev(criada.GetProperty("atual"));
        var editada = (await cliente.SincronizarAsync(Operacao("editar", rev, Lancar.Dados(conta, Lancar.Item(-200), Hoje, Hoje))))[0];
        var conflito = (await cliente.SincronizarAsync(Operacao("editar", rev, Lancar.Dados(conta, Lancar.Item(-300)))))[0];

        Assert.Equal("confirmado", editada.GetProperty("atual").Texto("status"));
        Assert.Equal("conflito", conflito.Texto("estado"));
        Assert.Equal(-200, conflito.GetProperty("atual").Valor());
        Assert.Equal((-200, -200), await cliente.SaldoAsync(conta));
        var excluida = (await cliente.SincronizarAsync(Operacao("excluir", Cliente.Rev(editada.GetProperty("atual")), null)))[0];
        Assert.Equal("aplicada", excluida.Texto("estado"));
        var mudancas = (await cliente.LerAsync("/api/sync")).GetProperty("mudancas").EnumerateArray().Where(m => m.Texto("entidade") == "lancamento").ToList();
        Assert.Equal(JsonValueKind.Null, Assert.Single(mudancas).GetProperty("dados").ValueKind);

        object Operacao(string acao, long? revBase, object? dados) =>
            new { opId = Guid.NewGuid(), entidade = "lancamento", id, acao, revBase, dados };
    }

    private static string Rota(JsonElement lancamento, string acao) => $"/api/lancamentos/{Cliente.Id(lancamento)}/{acao}";
}
