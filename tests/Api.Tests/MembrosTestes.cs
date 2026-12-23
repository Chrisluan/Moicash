using System.Net;
using System.Text;

namespace Api.Tests;

public sealed class MembrosTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    [Fact]
    public async Task ConviteAceitoTrocaDeEspacoENaoPodeSerReusado()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var convidado = await dono.ConvidarAsync(await servidor.NovoCliente().CadastrarAsync(), "leitor");
        var token = servidor.Emails.UltimoToken(convidado.Email, "/convite");

        var perfil = await convidado.LerAsync("/api/eu");

        Assert.Equal("leitor", perfil.GetProperty("espacoAtual").GetProperty("papel").GetString());
        Assert.Equal(2, perfil.GetProperty("espacos").GetArrayLength());
        await Cliente.ExigirAsync(
            await convidado.PostAsync("/api/convites/aceitar", new { token }), HttpStatusCode.BadRequest, "convite_invalido");
    }

    [Theory]
    [InlineData("{\"email\":\"a@b.com\"}")]
    [InlineData("{\"email\":\"a@b.com\",\"papel\":0}")]
    [InlineData("{\"email\":\"a@b.com\",\"papel\":\"rei\"}")]
    public async Task ConviteSemPapelValidoEhRecusado(string corpo)
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();

        await Cliente.ExigirAsync(
            await dono.Http.PostAsync("/api/convites", new StringContent(corpo, Encoding.UTF8, "application/json")),
            HttpStatusCode.BadRequest,
            "requisicao_invalida");
    }

    [Fact]
    public async Task ConviteDeOutroEmailEhRecusado()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var intruso = await servidor.NovoCliente().CadastrarAsync();
        var criado = await Cliente.CorpoAsync(
            await dono.PostAsync("/api/convites", new { email = "alguem@teste.com", papel = "editor" }));

        await Cliente.ExigirAsync(
            await intruso.PostAsync("/api/convites/aceitar", new { token = criado.GetProperty("token").GetString() }),
            HttpStatusCode.Forbidden,
            "convite_outro_email");
    }

    [Fact]
    public async Task ConviteCanceladoNaoVale()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var convidado = await servidor.NovoCliente().CadastrarAsync();
        var criado = await Cliente.CorpoAsync(
            await dono.PostAsync("/api/convites", new { email = convidado.Email, papel = "editor" }));
        var id = criado.GetProperty("convite").GetProperty("id").GetGuid();
        await Cliente.ExigirAsync(
            await dono.EnviarAsync(HttpMethod.Delete, $"/api/convites/{id}"), HttpStatusCode.NoContent);

        await Cliente.ExigirAsync(
            await convidado.PostAsync("/api/convites/aceitar", new { token = criado.GetProperty("token").GetString() }),
            HttpStatusCode.BadRequest,
            "convite_invalido");
    }

    [Fact]
    public async Task LeitorLeMasNaoEscreveNemAdministra()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        await dono.CriarTagAsync("Casa");
        var leitor = await dono.ConvidarAsync(await servidor.NovoCliente().CadastrarAsync(), "leitor");

        Assert.Equal(1, (await leitor.LerAsync("/api/tags")).GetProperty("itens").GetArrayLength());
        await Cliente.ExigirAsync(
            await leitor.PostAsync("/api/tags", new { nome = "X" }), HttpStatusCode.Forbidden, "sem_permissao");
        await Cliente.ExigirAsync(await leitor.Http.GetAsync("/api/membros"), HttpStatusCode.Forbidden);
        await Cliente.ExigirAsync(await leitor.Http.GetAsync("/api/convites"), HttpStatusCode.Forbidden);
        await Cliente.ExigirAsync(await leitor.Http.GetAsync("/api/auditoria"), HttpStatusCode.Forbidden);
        await Cliente.ExigirAsync(
            await leitor.PostAsync("/api/convites", new { email = "a@b.com", papel = "leitor" }), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PersonalizadoSegueNivelDoModulo()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        await dono.CriarTagAsync("Casa");
        var membro = await dono.ConvidarAsync(await servidor.NovoCliente().CadastrarAsync(), "personalizado");
        await Cliente.ExigirAsync(await membro.Http.GetAsync("/api/tags"), HttpStatusCode.Forbidden);
        var atual = await dono.MembroAsync(membro.Email);

        await Cliente.ExigirAsync(
            await dono.EnviarAsync(
                HttpMethod.Put,
                $"/api/membros/{atual.GetProperty("id").GetGuid()}",
                atual.GetProperty("rev").GetInt64(),
                new { papel = "personalizado", permissoes = new { cadastros = "escrita" } }),
            HttpStatusCode.OK);

        await membro.CriarTagAsync("Viagem");
    }

    [Fact]
    public async Task AdminNaoAlteraDonoNemCriaDono()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var admin = await dono.ConvidarAsync(await servidor.NovoCliente().CadastrarAsync(), "admin");
        var alvo = await admin.MembroAsync(dono.Email);
        var proprio = await admin.MembroAsync(admin.Email);

        await Cliente.ExigirAsync(await AlterarPapelAsync(admin, alvo, "leitor"), HttpStatusCode.Forbidden);
        await Cliente.ExigirAsync(await AlterarPapelAsync(admin, proprio, "dono"), HttpStatusCode.Forbidden);
        await Cliente.ExigirAsync(
            await admin.PostAsync("/api/convites", new { email = "a@b.com", papel = "dono" }), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UltimoDonoNaoSaiNemPerdePapel()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var membro = await dono.MembroAsync(dono.Email);

        await Cliente.ExigirAsync(await AlterarPapelAsync(dono, membro, "admin"), HttpStatusCode.Conflict, "ultimo_dono");
        await Cliente.ExigirAsync(await RemoverAsync(dono, membro), HttpStatusCode.Conflict, "ultimo_dono");
    }

    [Fact]
    public async Task DoisDonosRebaixadosAoMesmoTempoDeixamUm()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var segundo = await dono.ConvidarAsync(await servidor.NovoCliente().CadastrarAsync(), "dono");
        var membroUm = await dono.MembroAsync(dono.Email);
        var membroDois = await dono.MembroAsync(segundo.Email);

        var respostas = await Task.WhenAll(
            AlterarPapelAsync(dono, membroUm, "leitor"),
            AlterarPapelAsync(segundo, membroDois, "leitor"));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task MembroRemovidoPerdeAcessoEPodeVoltar()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var membro = await dono.ConvidarAsync(await servidor.NovoCliente().CadastrarAsync(), "editor");
        await Cliente.ExigirAsync(
            await RemoverAsync(dono, await dono.MembroAsync(membro.Email)), HttpStatusCode.NoContent);

        await Cliente.ExigirAsync(
            await membro.Http.GetAsync("/api/tags"), HttpStatusCode.Forbidden, "espaco_nao_selecionado");
        await dono.ConvidarAsync(membro, "leitor");
        await Cliente.ExigirAsync(await membro.Http.GetAsync("/api/tags"), HttpStatusCode.OK);
    }

    [Fact]
    public async Task NovoEspacoFicaSelecionado()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        await dono.CriarTagAsync("Casa");
        await Cliente.ExigirAsync(
            await dono.PostAsync("/api/espacos", new { nome = "Empresa", tipo = "empresarial" }), HttpStatusCode.OK);

        Assert.Equal("Empresa", (await dono.LerAsync("/api/eu")).GetProperty("espacoAtual").GetProperty("nome").GetString());
        Assert.Equal(0, (await dono.LerAsync("/api/tags")).GetProperty("itens").GetArrayLength());
    }

    [Fact]
    public async Task AuditoriaRegistraAntesEDepoisSemSegredos()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var tag = await dono.CriarTagAsync("Antiga");
        await dono.EnviarAsync(
            HttpMethod.Put,
            $"/api/tags/{tag.GetProperty("id").GetGuid()}",
            tag.GetProperty("rev").GetInt64(),
            new { nome = "Nova", arquivada = false });
        await dono.PostAsync("/api/convites", new { email = "a@b.com", papel = "leitor" });

        var pagina = await dono.LerAsync("/api/auditoria");
        var itens = pagina.GetProperty("itens").EnumerateArray().ToList();
        var edicao = itens.Single(i => i.GetProperty("acao").GetString() == "editar");

        Assert.Equal("Antiga", edicao.GetProperty("antes").GetProperty("nome").GetString());
        Assert.Equal("Nova", edicao.GetProperty("depois").GetProperty("nome").GetString());
        Assert.Equal("Pessoa Teste", edicao.GetProperty("usuario").GetString());
        Assert.DoesNotContain("tokenHash", pagina.GetRawText(), StringComparison.OrdinalIgnoreCase);
        var primeira = await dono.LerAsync("/api/auditoria?limite=1");
        var segunda = await dono.LerAsync($"/api/auditoria?limite=1&cursor={primeira.GetProperty("proximo").GetGuid()}");
        Assert.Equal(itens[1].GetProperty("id").GetGuid(), segunda.GetProperty("itens")[0].GetProperty("id").GetGuid());
    }

    private static Task<HttpResponseMessage> AlterarPapelAsync(Cliente autor, System.Text.Json.JsonElement membro, string papel) =>
        autor.EnviarAsync(
            HttpMethod.Put,
            $"/api/membros/{membro.GetProperty("id").GetGuid()}",
            membro.GetProperty("rev").GetInt64(),
            new { papel });

    private static Task<HttpResponseMessage> RemoverAsync(Cliente autor, System.Text.Json.JsonElement membro) =>
        autor.EnviarAsync(
            HttpMethod.Delete,
            $"/api/membros/{membro.GetProperty("id").GetGuid()}",
            membro.GetProperty("rev").GetInt64());
}
