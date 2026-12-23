using System.Net;
using System.Text.Json;

namespace Api.Tests;

public sealed class SincronizacaoTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    [Fact]
    public async Task ReenvioDoMesmoOpIdDevolveMesmoResultadoSemDuplicar()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var operacao = Criar(Guid.CreateVersion7(), "Casa");

        var primeira = (await cliente.SincronizarAsync(operacao))[0].GetRawText();
        var segunda = (await cliente.SincronizarAsync(operacao))[0].GetRawText();

        Assert.Contains("aplicada", primeira, StringComparison.Ordinal);
        Assert.Equal(primeira, segunda);
        Assert.Equal(1, (await cliente.LerAsync("/api/tags")).GetProperty("itens").GetArrayLength());
    }

    [Fact]
    public async Task ReenvioSimultaneoAplicaUmaVez()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var operacao = Criar(Guid.CreateVersion7(), "Casa");

        var respostas = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => cliente.SincronizarAsync(operacao)));

        Assert.Single(respostas.Select(r => r.GetRawText()).Distinct());
        Assert.Equal(1, (await cliente.LerAsync("/api/tags")).GetProperty("itens").GetArrayLength());
    }

    [Fact]
    public async Task RevBaseAntigaGeraConflitoComEstadoAtual()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var tag = await cliente.CriarTagAsync("Original");
        var id = tag.GetProperty("id").GetGuid();
        var rev = tag.GetProperty("rev").GetInt64();
        await cliente.SincronizarAsync(Editar(id, rev, "Servidor"));

        var conflito = (await cliente.SincronizarAsync(Editar(id, rev, "Aparelho")))[0];

        Assert.Equal("conflito", conflito.GetProperty("estado").GetString());
        Assert.Equal("Servidor", conflito.GetProperty("atual").GetProperty("nome").GetString());
        Assert.Equal("Servidor", (await cliente.LerAsync($"/api/tags/{id}")).GetProperty("nome").GetString());
    }

    [Fact]
    public async Task OperacaoInvalidaNaoImpedeAsOutras()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();

        var resultados = await cliente.SincronizarAsync(
            Criar(Guid.CreateVersion7(), string.Empty),
            new { opId = Guid.NewGuid(), entidade = "nada", id = Guid.NewGuid(), acao = "criar" },
            Criar(Guid.CreateVersion7(), "Valida"),
            Criar(Guid.CreateVersion7(), "Valida"));

        Assert.Equal(
            ["rejeitada", "rejeitada", "aplicada", "rejeitada"],
            resultados.EnumerateArray().Select(r => r.GetProperty("estado").GetString()));
        Assert.Equal("duplicado", resultados[3].GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task ExclusaoViraTombstoneEEdicaoPosteriorConflita()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var tag = await cliente.CriarTagAsync("Some");
        var id = tag.GetProperty("id").GetGuid();
        var rev = tag.GetProperty("rev").GetInt64();
        await Cliente.ExigirAsync(await cliente.EnviarAsync(HttpMethod.Delete, $"/api/tags/{id}", rev), HttpStatusCode.NoContent);

        var mudancas = await MudancasAsync(cliente, rev);
        var edicao = (await cliente.SincronizarAsync(Editar(id, rev, "Volta")))[0];

        var tombstone = mudancas.GetProperty("mudancas").EnumerateArray().Single();
        Assert.Equal(id, tombstone.GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, tombstone.GetProperty("dados").ValueKind);
        Assert.Equal("conflito", edicao.GetProperty("estado").GetString());
        await cliente.CriarTagAsync("Some");
    }

    [Fact]
    public async Task PaginacaoEntregaTudoEmOrdem()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        for (var i = 0; i < 7; i++)
        {
            await cliente.CriarTagAsync($"Tag {i}");
        }

        var revs = new List<long>();
        long desde = 0;
        bool temMais;
        do
        {
            var pagina = await MudancasAsync(cliente, desde, 3);
            revs.AddRange(pagina.GetProperty("mudancas").EnumerateArray().Select(m => m.GetProperty("rev").GetInt64()));
            desde = pagina.GetProperty("rev").GetInt64();
            temMais = pagina.GetProperty("temMais").GetBoolean();
        }
        while (temMais);

        Assert.Equal(8, revs.Count);
        Assert.Equal(revs.Order(), revs);
    }

    [Fact]
    public async Task EscritasSimultaneasNuncaEscondemRev()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var vistos = new HashSet<Guid>();
        var escritas = Task.WhenAll(Enumerable.Range(0, 30).Select(i => cliente.CriarTagAsync($"Tag {i}")));
        long desde = 0;
        bool terminou;
        do
        {
            terminou = escritas.IsCompleted;
            var pagina = await MudancasAsync(cliente, desde);
            vistos.UnionWith(pagina.GetProperty("mudancas").EnumerateArray()
                .Where(m => m.GetProperty("entidade").GetString() == "tag")
                .Select(m => m.GetProperty("id").GetGuid()));
            desde = pagina.GetProperty("rev").GetInt64();
        }
        while (!terminou);

        var criadas = await escritas;
        Assert.Equal(30, criadas.Select(t => t.GetProperty("rev").GetInt64()).Distinct().Count());
        Assert.Equal(criadas.Select(t => t.GetProperty("id").GetGuid()).Order(), vistos.Order());
    }

    [Fact]
    public async Task MudancaDePermissaoForcaRessincronizacao()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        await dono.CriarTagAsync("Casa");
        var membro = await dono.ConvidarAsync(await servidor.NovoCliente().CadastrarAsync(), "editor");
        var inicial = await MudancasAsync(membro, 0);
        var atual = await dono.MembroAsync(membro.Email);
        await dono.EnviarAsync(
            HttpMethod.Put,
            $"/api/membros/{atual.GetProperty("id").GetGuid()}",
            atual.GetProperty("rev").GetInt64(),
            new { papel = "personalizado" });

        var depois = await MudancasAsync(membro, inicial.GetProperty("rev").GetInt64());
        var completa = await membro.LerAsync("/api/sync?desde=0");

        Assert.True(depois.GetProperty("ressincronizar").GetBoolean());
        Assert.Equal(0, depois.GetProperty("rev").GetInt64());
        Assert.Equal(0, completa.GetProperty("mudancas").GetArrayLength());
    }

    [Fact]
    public async Task LeitorNaoEscrevePeloSync()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var leitor = await dono.ConvidarAsync(await servidor.NovoCliente().CadastrarAsync(), "leitor");

        var resultado = (await leitor.SincronizarAsync(Criar(Guid.CreateVersion7(), "X")))[0];

        Assert.Equal("rejeitada", resultado.GetProperty("estado").GetString());
        Assert.Equal("sem_permissao", resultado.GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task EdicaoExigeIfMatchAtual()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var tag = await cliente.CriarTagAsync("Casa");
        var rota = $"/api/tags/{tag.GetProperty("id").GetGuid()}";
        var rev = tag.GetProperty("rev").GetInt64();
        var dados = new { nome = "Nova", arquivada = false };

        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, rota, corpo: dados), HttpStatusCode.PreconditionRequired, "rev_ausente");
        await Cliente.ExigirAsync(await cliente.EnviarAsync(HttpMethod.Put, rota, rev, dados), HttpStatusCode.OK);
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, rota, rev, dados), HttpStatusCode.PreconditionFailed, "rev_divergente");
    }

    private static object Criar(Guid id, string nome) =>
        new { opId = Guid.NewGuid(), entidade = "tag", id, acao = "criar", dados = new { nome, arquivada = false } };

    private static object Editar(Guid id, long revBase, string nome) =>
        new { opId = Guid.NewGuid(), entidade = "tag", id, acao = "editar", revBase, dados = new { nome, arquivada = false } };

    private static Task<JsonElement> MudancasAsync(Cliente cliente, long desde, int limite = 500) =>
        cliente.LerAsync($"/api/sync?desde={desde}&limite={limite}&permissao=1");
}
