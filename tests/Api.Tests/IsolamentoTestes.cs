using System.Net;
using Dados;
using Dominio.Cadastros;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests;

public sealed class IsolamentoTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    private static readonly string[] RotasPublicas =
    [
        "/api/auth/opcoes",
        "/api/auth/cadastrar",
        "/api/auth/entrar",
        "/api/auth/mobile/entrar",
        "/api/auth/mobile/renovar",
        "/api/auth/recuperar-senha",
        "/api/auth/redefinir-senha",
        "/api/auth/confirmar-email",
        "/api/{**resto}",
    ];

    [Fact]
    public void SomenteRotasConhecidasSaoPublicas()
    {
        var publicas = servidor.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.StartsWith("/api", StringComparison.Ordinal) == true)
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null || e.Metadata.GetMetadata<IAuthorizeData>() is null)
            .Select(e => e.RoutePattern.RawText);

        Assert.Equal(RotasPublicas.Order(), publicas.Order());
    }

    [Fact]
    public async Task TagDeOutroTenantResponde404()
    {
        var a = await servidor.NovoCliente().CadastrarAsync();
        var b = await servidor.NovoCliente().CadastrarAsync();
        var tag = await a.CriarTagAsync("Segredo");
        var rota = $"/api/tags/{tag.GetProperty("id").GetGuid()}";
        var rev = tag.GetProperty("rev").GetInt64();

        await Cliente.ExigirAsync(await b.Http.GetAsync(rota), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(
            await b.EnviarAsync(HttpMethod.Put, rota, rev, new { nome = "X", arquivada = false }), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await b.EnviarAsync(HttpMethod.Delete, rota, rev), HttpStatusCode.NotFound);
        Assert.Equal(0, (await b.LerAsync("/api/tags")).GetProperty("itens").GetArrayLength());
        Assert.Equal("Segredo", (await a.LerAsync(rota)).GetProperty("nome").GetString());
    }

    [Fact]
    public async Task MesmoIdEmDoisTenantsNaoColide()
    {
        var a = await servidor.NovoCliente().CadastrarAsync();
        var b = await servidor.NovoCliente().CadastrarAsync();
        var id = Guid.CreateVersion7();

        await Cliente.ExigirAsync(await a.PostAsync("/api/tags", new { id, nome = "De A" }), HttpStatusCode.Created);
        await Cliente.ExigirAsync(await b.PostAsync("/api/tags", new { id, nome = "De B" }), HttpStatusCode.Created);

        Assert.Equal("De A", (await a.LerAsync($"/api/tags/{id}")).GetProperty("nome").GetString());
    }

    [Fact]
    public async Task MembrosConvitesEspacosESessoesDeOutroRespondem404()
    {
        var a = await servidor.NovoCliente().CadastrarAsync();
        var b = await servidor.NovoCliente().CadastrarAsync();
        var membro = await a.MembroAsync(a.Email);
        var convite = await Cliente.CorpoAsync(await a.PostAsync("/api/convites", new { email = "c@d.com", papel = "leitor" }));
        var espaco = (await a.LerAsync("/api/eu")).GetProperty("espacoAtual").GetProperty("id").GetGuid();
        var sessao = (await a.LerAsync("/api/eu/sessoes"))[0].GetProperty("id").GetGuid();
        var rotaMembro = $"/api/membros/{membro.GetProperty("id").GetGuid()}";
        var rev = membro.GetProperty("rev").GetInt64();

        await Cliente.ExigirAsync(await b.EnviarAsync(HttpMethod.Put, rotaMembro, rev, new { papel = "leitor" }), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await b.EnviarAsync(HttpMethod.Delete, rotaMembro, rev), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(
            await b.EnviarAsync(HttpMethod.Delete, $"/api/convites/{convite.GetProperty("convite").GetProperty("id").GetGuid()}"),
            HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await b.PostAsync($"/api/espacos/{espaco}/selecionar"), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await b.EnviarAsync(HttpMethod.Delete, $"/api/eu/sessoes/{sessao}"), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await a.Http.GetAsync("/api/eu"), HttpStatusCode.OK);
    }

    [Fact]
    public async Task ListasEAuditoriaMostramSomenteOProprioTenant()
    {
        var a = await servidor.NovoCliente().CadastrarAsync();
        var b = await servidor.NovoCliente().CadastrarAsync();
        await a.CriarTagAsync("Exclusiva de A");
        await a.PostAsync("/api/convites", new { email = "convidado@a.com", papel = "leitor" });

        foreach (var rota in new[] { "/api/membros", "/api/convites", "/api/auditoria", "/api/sync" })
        {
            var texto = (await b.LerAsync(rota)).GetRawText();
            Assert.DoesNotContain("Exclusiva de A", texto, StringComparison.Ordinal);
            Assert.DoesNotContain("convidado@a.com", texto, StringComparison.Ordinal);
            Assert.DoesNotContain(a.Email, texto, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task SyncNaoAlteraOutroTenant()
    {
        var a = await servidor.NovoCliente().CadastrarAsync();
        var b = await servidor.NovoCliente().CadastrarAsync();
        var tag = await a.CriarTagAsync("Segredo");

        var resultado = (await b.SincronizarAsync(new
        {
            opId = Guid.NewGuid(),
            entidade = "tag",
            id = tag.GetProperty("id").GetGuid(),
            acao = "editar",
            revBase = tag.GetProperty("rev").GetInt64(),
            dados = new { nome = "Invadida" },
        }))[0];

        Assert.Equal("rejeitada", resultado.GetProperty("estado").GetString());
        Assert.DoesNotContain("Segredo", resultado.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ContextoSemTenantLancaExcecao()
    {
        await using var escopo = servidor.Services.CreateAsyncScope();
        var contexto = escopo.ServiceProvider.GetRequiredService<FinancasContexto>();

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => contexto.Tags.ToListAsync());
    }

    [Fact]
    public async Task InterceptorRecusaTenantDivergente()
    {
        await using var escopo = servidor.Services.CreateAsyncScope();
        escopo.ServiceProvider.GetRequiredService<ContextoAtual>().DefinirTenant(Guid.CreateVersion7());
        var contexto = escopo.ServiceProvider.GetRequiredService<FinancasContexto>();
        contexto.Tags.Add(new Tag { TenantId = Guid.CreateVersion7(), Id = Guid.CreateVersion7(), Nome = "X" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => contexto.SaveChangesAsync());
    }
}
