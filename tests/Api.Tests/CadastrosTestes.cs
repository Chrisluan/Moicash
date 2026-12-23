using System.Net;
using System.Text.Json;

namespace Api.Tests;

public sealed class CadastrosTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    [Theory]
    [InlineData("contas", """{"nome":"Banco","tipo":"corrente"}""", """{"nome":"Outro","tipo":"poupanca"}""")]
    [InlineData("categorias", """{"nome":"Casa","tipo":"despesa"}""", """{"nome":"Lar","tipo":"despesa"}""")]
    [InlineData("centros", """{"nome":"Loja","tipo":"custo"}""", """{"nome":"Filial","tipo":"lucro"}""")]
    [InlineData("projetos", """{"nome":"Obra","inicio":"2027-01-01"}""", """{"nome":"Reforma"}""")]
    [InlineData("contatos", """{"nome":"Ana","tipo":"cliente"}""", """{"nome":"Bia","tipo":"ambos"}""")]
    [InlineData("tags", """{"nome":"Viagem"}""", """{"nome":"Férias"}""")]
    public async Task CicloDeVidaComRev(string recurso, string novo, string alterado)
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var criado = await cliente.CriarAsync(recurso, JsonSerializer.Deserialize<JsonElement>(novo));
        var rota = $"/api/{recurso}/{Cliente.Id(criado)}";
        var dados = JsonSerializer.Deserialize<JsonElement>(alterado);

        await Cliente.ExigirAsync(await cliente.EnviarAsync(HttpMethod.Put, rota, null, dados), HttpStatusCode.PreconditionRequired);
        var resposta = await cliente.EnviarAsync(HttpMethod.Put, rota, Cliente.Rev(criado), dados);
        await Cliente.ExigirAsync(resposta, HttpStatusCode.OK);
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, rota, Cliente.Rev(criado), dados), HttpStatusCode.PreconditionFailed);
        var atual = (await cliente.LerAsync($"/api/{recurso}")).GetProperty("itens").EnumerateArray().Single();
        Assert.Equal(dados.Texto("nome"), atual.Texto("nome"));
        await Cliente.ExigirAsync(await cliente.EnviarAsync(HttpMethod.Delete, rota, Cliente.Rev(atual)), HttpStatusCode.NoContent);
        await Cliente.ExigirAsync(await cliente.Http.GetAsync(rota), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ValidacoesDeCadastro()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();

        await RecusaAsync("contatos", new { nome = "X", tipo = "cliente", documento = "123" }, HttpStatusCode.BadRequest, "documento_invalido");
        await RecusaAsync("contas", new { nome = "X", tipo = "cartao" }, HttpStatusCode.BadRequest, "tipo_indisponivel");
        await RecusaAsync("contas", new { nome = "X", tipo = "corrente", moeda = "real" }, HttpStatusCode.BadRequest, "moeda_invalida");
        await RecusaAsync("contas", new { nome = (string?)null, tipo = "corrente" }, HttpStatusCode.BadRequest, "nome_invalido");
        await RecusaAsync("projetos", new { nome = "X", inicio = "2027-02-01", fim = "2027-01-01" }, HttpStatusCode.BadRequest, "periodo_invalido");
        await cliente.CriarContaAsync("Banco");
        await RecusaAsync("contas", new { nome = "BANCO", tipo = "corrente" }, HttpStatusCode.Conflict, "duplicado");

        async Task RecusaAsync(string recurso, object corpo, HttpStatusCode status, string codigo) =>
            await Cliente.ExigirAsync(await cliente.PostAsync($"/api/{recurso}", corpo), status, codigo);
    }

    [Fact]
    public async Task ArvoreDeCategorias()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var casa = await cliente.CriarAsync("categorias", new { nome = "Casa", tipo = "despesa" });
        var casaId = Cliente.Id(casa);
        var luz = await cliente.CriarAsync("categorias", new { nome = "Luz", tipo = "despesa", paiId = casaId });
        await cliente.CriarAsync("categorias", new { nome = "Luz", tipo = "despesa" });

        await Cliente.ExigirAsync(
            await cliente.PostAsync("/api/categorias", new { nome = "Luz", tipo = "despesa", paiId = casaId }),
            HttpStatusCode.Conflict, "duplicado");
        await Cliente.ExigirAsync(
            await cliente.PostAsync("/api/categorias", new { nome = "Venda", tipo = "receita", paiId = casaId }),
            HttpStatusCode.BadRequest, "referencia_invalida");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, $"/api/categorias/{casaId}", Cliente.Rev(casa), new { nome = "Casa", tipo = "despesa", paiId = Cliente.Id(luz) }),
            HttpStatusCode.BadRequest, "categoria_em_ciclo");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/categorias/{casaId}", Cliente.Rev(casa)), HttpStatusCode.Conflict, "em_uso");
    }

    [Fact]
    public async Task CadastroEmUsoNaoExcluiMasMescla()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("Banco");
        var categorias = await ParAsync("categorias", new { nome = "A", tipo = "despesa" }, new { nome = "B", tipo = "despesa" });
        var centros = await ParAsync("centros", new { nome = "A", tipo = "custo" }, new { nome = "B", tipo = "custo" });
        var projetos = await ParAsync("projetos", new { nome = "A" }, new { nome = "B" });
        var contatos = await ParAsync("contatos", new { nome = "A", tipo = "cliente" }, new { nome = "B", tipo = "cliente" });
        var tags = await ParAsync("tags", new { nome = "A" }, new { nome = "B" });
        var lancamento = await cliente.CriarAsync("lancamentos", new
        {
            contaId = conta,
            descricao = "Uso",
            dataPrevista = Lancar.Hoje,
            contatoId = Cliente.Id(contatos.Origem),
            tagIds = new[] { Cliente.Id(tags.Origem), Cliente.Id(tags.Destino) },
            recorrencia = new { tipo = "fixa", frequencia = "anual" },
            itens = new[]
            {
                new
                {
                    tipo = "despesa",
                    valorCentavos = -100,
                    categoriaId = Cliente.Id(categorias.Origem),
                    centroId = Cliente.Id(centros.Origem),
                    projetoId = Cliente.Id(projetos.Origem),
                },
            },
        });

        foreach (var (recurso, par) in new[]
        {
            ("categorias", categorias), ("centros", centros), ("projetos", projetos), ("contatos", contatos), ("tags", tags),
        })
        {
            await Cliente.ExigirAsync(
                await cliente.EnviarAsync(HttpMethod.Delete, $"/api/{recurso}/{Cliente.Id(par.Origem)}", Cliente.Rev(par.Origem)),
                HttpStatusCode.Conflict, "em_uso");
            await cliente.AgirAsync(par.Origem, recurso, "mesclar", new { destinoId = Cliente.Id(par.Destino) });
            await Cliente.ExigirAsync(await cliente.Http.GetAsync($"/api/{recurso}/{Cliente.Id(par.Origem)}"), HttpStatusCode.NotFound);
        }

        var atual = await cliente.LerAsync($"/api/lancamentos/{Cliente.Id(lancamento)}");
        var item = atual.GetProperty("itens")[0];
        Assert.Equal(Cliente.Id(categorias.Destino), item.GetProperty("categoriaId").GetGuid());
        Assert.Equal(Cliente.Id(centros.Destino), item.GetProperty("centroId").GetGuid());
        Assert.Equal(Cliente.Id(projetos.Destino), item.GetProperty("projetoId").GetGuid());
        Assert.Equal(Cliente.Id(contatos.Destino), atual.GetProperty("contatoId").GetGuid());
        Assert.Equal(Cliente.Id(tags.Destino), atual.GetProperty("tagIds").EnumerateArray().Single().GetGuid());
        Assert.True(Cliente.Rev(atual) > Cliente.Rev(lancamento));

        async Task<(JsonElement Origem, JsonElement Destino)> ParAsync(string recurso, object a, object b) =>
            (await cliente.CriarAsync(recurso, a), await cliente.CriarAsync(recurso, b));
    }

    [Fact]
    public async Task ContaEmUsoSoPodeSerArquivada()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarAsync("contas", new { nome = "Banco", tipo = "corrente", saldoInicialData = "2026-01-05" });
        var id = Cliente.Id(conta);
        await cliente.CriarAsync("lancamentos", Lancar.Dados(id, Lancar.Item(-100)));

        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Delete, $"/api/contas/{id}", Cliente.Rev(conta)), HttpStatusCode.Conflict, "em_uso");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, $"/api/contas/{id}", Cliente.Rev(conta), new { nome = "Banco", tipo = "corrente", moeda = "USD" }),
            HttpStatusCode.Conflict, "moeda_em_uso");
        var arquivada = await cliente.EnviarAsync(
            HttpMethod.Put, $"/api/contas/{id}", Cliente.Rev(conta), new { nome = "Banco", tipo = "corrente", arquivada = true });
        await Cliente.ExigirAsync(arquivada, HttpStatusCode.OK);
        Assert.Equal("2026-01-05", (await Cliente.CorpoAsync(arquivada)).Texto("saldoInicialData"));
        await Cliente.ExigirAsync(
            await cliente.PostAsync("/api/lancamentos", Lancar.Dados(id, Lancar.Item(-100))), HttpStatusCode.Conflict, "conta_arquivada");
    }

    [Fact]
    public async Task PermissaoPorContaLimitaLeituraEEscrita()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var livre = await dono.CriarContaAsync("Livre", 1_000);
        var leitura = await dono.CriarContaAsync("Leitura");
        var secreta = await dono.CriarContaAsync("Secreta", 99_999);
        var oculto = await dono.CriarAsync("lancamentos", Lancar.Dados(secreta, Lancar.Item(-777), descricao: "Oculto"));
        await dono.CriarAsync("lancamentos", Lancar.Dados(leitura, Lancar.Item(-10)));
        var membro = await servidor.NovoCliente().CadastrarAsync();
        await Cliente.ExigirAsync(
            await dono.PostAsync("/api/convites", new { email = membro.Email, papel = "personalizado", contas = new Dictionary<Guid, string> { [Guid.NewGuid()] = "leitura" } }),
            HttpStatusCode.BadRequest, "referencia_invalida");
        var convite = await Cliente.CorpoAsync(await dono.PostAsync("/api/convites", new
        {
            email = membro.Email,
            papel = "personalizado",
            permissoes = new { lancamentos = "escrita", cadastros = "escrita" },
            contas = new Dictionary<Guid, string> { [livre] = "escrita", [leitura] = "leitura" },
        }));
        await membro.PostAsync("/api/convites/aceitar", new { token = convite.Texto("token") });

        var contas = (await membro.LerAsync("/api/contas")).GetProperty("itens").EnumerateArray().Select(Cliente.Id).ToHashSet();
        Assert.True(contas.SetEquals([livre, leitura]));
        Assert.Equal(2, (await membro.LerAsync("/api/contas/saldos")).GetProperty("contas").GetArrayLength());
        Assert.Single(await membro.TodosAsync());
        Assert.DoesNotContain("Oculto", (await membro.LerAsync("/api/sync")).GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("Secreta", (await membro.LerAsync("/api/sync")).GetRawText(), StringComparison.Ordinal);
        await Cliente.ExigirAsync(await membro.Http.GetAsync($"/api/lancamentos/{Cliente.Id(oculto)}"), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(
            await membro.Http.GetAsync($"/api/contas/{secreta}/extrato?de=2026-01-01&ate=2027-12-31"), HttpStatusCode.NotFound);
        await membro.CriarAsync("lancamentos", Lancar.Dados(livre, Lancar.Item(-5)));
        await RecusaAsync(Lancar.Dados(leitura, Lancar.Item(-5)), HttpStatusCode.Forbidden, "sem_permissao");
        await RecusaAsync(Lancar.Dados(secreta, Lancar.Item(-5)), HttpStatusCode.BadRequest, "referencia_invalida");
        await RecusaAsync(Lancar.Dados(livre, Lancar.Para(secreta, -5)), HttpStatusCode.BadRequest, "referencia_invalida");
        await RecusaAsync(Lancar.Dados(livre, Lancar.Para(leitura, -5)), HttpStatusCode.Forbidden, "sem_permissao");
        await Cliente.ExigirAsync(
            await membro.PostAsync("/api/contas", new { nome = "Nova", tipo = "corrente" }), HttpStatusCode.Forbidden, "sem_permissao");

        async Task RecusaAsync(object dados, HttpStatusCode status, string codigo) =>
            await Cliente.ExigirAsync(await membro.PostAsync("/api/lancamentos", dados), status, codigo);
    }
}
