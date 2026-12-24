using System.Net;
using System.Text.Json;

namespace Api.Tests;

public sealed class PlanosTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private const string Basico = "01900000-0000-7000-8000-000000000001";
    private const string Plus = "01900000-0000-7000-8000-000000000003";

    private static DateOnly Hoje => Lancar.Hoje;

    [Fact]
    public async Task EspacoSemAssinaturaNaoTemLimite()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        await cliente.CriarContaAsync("Dólar", 0, "USD");

        var plano = await cliente.LerAsync("/api/plano");

        Assert.Equal(JsonValueKind.Null, plano.GetProperty("nome").ValueKind);
        Assert.Equal(JsonValueKind.Null, plano.GetProperty("lancamentosMes").ValueKind);
        Assert.Equal(1, plano.GetProperty("uso").GetProperty("moedasExtras").GetInt32());
    }

    [Fact]
    public async Task LimiteBloqueiaSoACriacao()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("Banco");
        var primeiro = await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-100)));
        await cliente.CriarAsync(
            "lancamentos", Lancar.Dados(conta, Lancar.Item(-100), recorrencia: new { tipo = "parcelada", frequencia = "mensal", parcelas = 12 }));
        await AssinarAsync(cliente, Basico);
        await PlanoAsync(Basico, 2);

        try
        {
            await Cliente.ExigirAsync(
                await cliente.PostAsync("/api/lancamentos", Lancar.Dados(conta, Lancar.Item(-100))), HttpStatusCode.Conflict, "limite_lancamentos");
            await Cliente.ExigirAsync(
                await cliente.PostAsync("/api/contas", new { nome = "Dólar", tipo = "corrente", moeda = "USD" }), HttpStatusCode.Conflict, "limite_moedas");
            await Cliente.ExigirAsync(
                await cliente.PostAsync("/api/convites", new { email = "outra@teste.com", papel = "leitor" }), HttpStatusCode.Conflict, "limite_usuarios");
            await Cliente.ExigirAsync(
                await cliente.EnviarAsync(HttpMethod.Put, $"/api/lancamentos/{Cliente.Id(primeiro)}", Cliente.Rev(primeiro), Lancar.Dados(conta, Lancar.Item(-200))),
                HttpStatusCode.OK);
            var plano = await cliente.LerAsync("/api/plano");
            Assert.Equal(2, plano.GetProperty("uso").GetProperty("lancamentos").GetInt32());
            Assert.Equal("Básico", plano.Texto("nome"));
        }
        finally
        {
            await PlanoAsync(Basico, 100);
        }
    }

    [Fact]
    public async Task AssinaturaVencidaDeixaSomenteLeitura()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("Banco", 500);
        await AssinarAsync(cliente, Plus, Hoje.AddDays(-1));

        await Cliente.ExigirAsync(
            await cliente.PostAsync("/api/lancamentos", Lancar.Dados(conta, Lancar.Item(-100))), HttpStatusCode.Conflict, "assinatura_vencida");
        Assert.Equal(500, (await cliente.SaldoAsync(conta)).Confirmado);
        Assert.Equal(HttpStatusCode.OK, (await cliente.Http.GetAsync("/api/lancamentos/exportar?formato=csv")).StatusCode);
        Assert.True((await cliente.LerAsync("/api/plano")).GetProperty("vencida").GetBoolean());

        await AssinarAsync(cliente, Plus, Hoje);
        await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-100)));
    }

    [Fact]
    public async Task ConviteAceitoNaoContaDuasVezes()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        await AssinarAsync(dono, Plus);
        await dono.ConvidarAsync(await servidor.NovoCliente().CadastrarAsync(), "leitor");

        Assert.Equal(1, (await dono.LerAsync("/api/plano")).GetProperty("uso").GetProperty("usuariosExtras").GetInt32());
        await Cliente.ExigirAsync(
            await dono.PostAsync("/api/convites", new { email = "mais@teste.com", papel = "leitor" }), HttpStatusCode.Conflict, "limite_usuarios");
    }

    [Fact]
    public async Task AdministracaoSoExisteParaOAdministrador()
    {
        var comum = await servidor.NovoCliente().CadastrarAsync();
        var espaco = await EspacoAsync(comum);
        foreach (var resposta in new[]
        {
            await comum.Http.GetAsync("/api/admin/espacos"),
            await comum.Http.GetAsync("/api/admin/planos"),
            await comum.EnviarAsync(HttpMethod.Put, $"/api/admin/espacos/{espaco}/assinatura", null, new { planoId = Plus }),
            await comum.EnviarAsync(HttpMethod.Put, $"/api/admin/planos/{Plus}", null, Dados(9)),
        })
        {
            await Cliente.ExigirAsync(resposta, HttpStatusCode.NotFound);
        }

        Assert.False((await comum.LerAsync("/api/eu")).GetProperty("administrador").GetBoolean());
        var admin = await servidor.AdministradorAsync();
        Assert.True((await admin.LerAsync("/api/eu")).GetProperty("administrador").GetBoolean());
        var achado = Assert.Single((await admin.LerAsync($"/api/admin/espacos?busca={comum.Email}")).GetProperty("itens").EnumerateArray());
        Assert.Equal(espaco, Cliente.Id(achado));
        Assert.Equal(1, achado.GetProperty("membros").GetInt32());
        Assert.Equal(5, (await admin.LerAsync("/api/admin/planos")).GetArrayLength());
    }

    [Fact]
    public async Task ExcluirContaApagaOsDadosESaiDosEspacos()
    {
        var pessoa = await servidor.NovoCliente().CadastrarAsync();
        var espaco = await EspacoAsync(pessoa);
        var conta = await pessoa.CriarContaAsync("Banco", 500);
        await pessoa.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-100), Hoje, Hoje));
        await AssinarAsync(pessoa, Plus);
        Directory.CreateDirectory(Path.Combine(servidor.PastaDados, "anexos", espaco.ToString()));
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var outraConta = await dono.CriarContaAsync("Do dono", 700);
        await dono.ConvidarAsync(pessoa, "editor");

        await Cliente.ExigirAsync(await pessoa.PostAsync("/api/eu/excluir", new { senha = "errada-errada" }), HttpStatusCode.Unauthorized);
        await Cliente.ExigirAsync(await pessoa.PostAsync("/api/eu/excluir", new { senha = Cliente.Senha }), HttpStatusCode.NoContent);

        Assert.Equal(HttpStatusCode.Unauthorized, (await pessoa.Http.GetAsync("/api/eu")).StatusCode);
        await Cliente.ExigirAsync(await servidor.NovoCliente().EntrarAsync(pessoa.Email), HttpStatusCode.Unauthorized);
        foreach (var tabela in new[] { "conta", "lancamento", "lancamento_item", "membro", "auditoria", "assinatura" })
        {
            Assert.Equal(0, await ContarAsync(tabela, "tenant_id", espaco));
        }

        Assert.Equal(0, await ContarAsync("tenant", "id", espaco));
        Assert.Equal(0, await servidor.ContarAsync($"SELECT COUNT(*) FROM `{servidor.NomeBanco}`.usuario WHERE email = '{pessoa.Email}'"));
        Assert.False(Directory.Exists(Path.Combine(servidor.PastaDados, "anexos", espaco.ToString())));
        Assert.Equal(700, (await dono.SaldoAsync(outraConta)).Confirmado);
        Assert.Single((await dono.LerAsync("/api/membros")).GetProperty("itens").EnumerateArray());
        await servidor.NovoCliente(pessoa.Email).CadastrarAsync();
    }

    [Fact]
    public async Task UnicoDonoDeEspacoCompartilhadoPrecisaPassarAPropriedade()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        await dono.ConvidarAsync(await servidor.NovoCliente().CadastrarAsync(), "admin");

        await Cliente.ExigirAsync(
            await dono.PostAsync("/api/eu/excluir", new { senha = Cliente.Senha }), HttpStatusCode.Conflict, "espaco_compartilhado");
        Assert.Equal(HttpStatusCode.OK, (await dono.Http.GetAsync("/api/eu")).StatusCode);
    }

    private static object Dados(int lancamentos) => new
    {
        nome = "Básico",
        precoCentavos = 0,
        lancamentosMes = lancamentos,
        anexosMb = 0,
        usuariosExtras = 0,
        moedasExtras = 0,
        padrao = false,
    };

    private static async Task<Guid> EspacoAsync(Cliente cliente) =>
        (await cliente.LerAsync("/api/eu")).GetProperty("espacoAtual").GetProperty("id").GetGuid();

    private async Task AssinarAsync(Cliente cliente, string plano, DateOnly? venceEm = null)
    {
        var admin = await servidor.AdministradorAsync();
        await Cliente.ExigirAsync(
            await admin.EnviarAsync(
                HttpMethod.Put, $"/api/admin/espacos/{await EspacoAsync(cliente)}/assinatura", null, new { planoId = plano, venceEm }),
            HttpStatusCode.NoContent);
    }

    private async Task PlanoAsync(string id, int lancamentos)
    {
        var admin = await servidor.AdministradorAsync();
        await Cliente.ExigirAsync(
            await admin.EnviarAsync(HttpMethod.Put, $"/api/admin/planos/{id}", null, Dados(lancamentos)), HttpStatusCode.NoContent);
    }

    private Task<long> ContarAsync(string tabela, string coluna, Guid id) =>
        servidor.ContarAsync($"SELECT COUNT(*) FROM `{servidor.NomeBanco}`.{tabela} WHERE {coluna} = UNHEX('{id:N}')");
}
