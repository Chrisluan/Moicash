using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Api.Infra.Email;

namespace Api.Tests;

public sealed class EmailsCapturados : IEnviadorEmail
{
    private readonly ConcurrentQueue<MensagemEmail> mensagens = new();

    public string? UrlApp => "https://app.teste";

    public void Enfileirar(MensagemEmail mensagem) => mensagens.Enqueue(mensagem);

    public int Contar(string para, string trecho) =>
        mensagens.Count(m => m.Para == para && m.Texto.Contains(trecho, StringComparison.Ordinal));

    public string UltimoToken(string para, string pagina)
    {
        var texto = mensagens.Last(m => m.Para == para && m.Texto.Contains(pagina, StringComparison.Ordinal)).Texto;
        return texto.Split($"{pagina}#")[1].Split('\n')[0];
    }
}

public sealed class Cliente
{
    public const string Senha = "senha-de-teste-1";

    public Cliente(HttpClient http, string? email = null)
    {
        Http = http;
        Email = email ?? $"{Guid.NewGuid():N}@teste.com";
        http.DefaultRequestHeaders.Add("X-App", "teste");
    }

    public HttpClient Http { get; }

    public string Email { get; }

    public async Task<Cliente> CadastrarAsync()
    {
        var resposta = await PostAsync("/api/auth/cadastrar", new
        {
            nome = "Pessoa Teste",
            email = Email,
            senha = Senha,
            nomeEspaco = "Meu espaço",
            tipoEspaco = "pessoal",
        });
        await ExigirAsync(resposta, HttpStatusCode.NoContent);
        return this;
    }

    public Task<HttpResponseMessage> EntrarAsync(string email, string senha = Senha, string? codigoMfa = null) =>
        PostAsync("/api/auth/entrar", new { email, senha, codigoMfa });

    public Task<HttpResponseMessage> PostAsync(string rota, object? corpo = null) =>
        Http.PostAsJsonAsync(rota, corpo ?? new { });

    public Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string rota, long? rev = null, object? corpo = null)
    {
        var requisicao = new HttpRequestMessage(metodo, rota);
        if (corpo is not null)
        {
            requisicao.Content = JsonContent.Create(corpo);
        }

        if (rev is { } valor)
        {
            requisicao.Headers.IfMatch.Add(new EntityTagHeaderValue($"\"{valor}\""));
        }

        return Http.SendAsync(requisicao);
    }

    public Task<JsonElement> LerAsync(string rota) => Http.GetFromJsonAsync<JsonElement>(rota);

    public async Task<JsonElement> CriarAsync(string recurso, object corpo)
    {
        var resposta = await PostAsync($"/api/{recurso}", corpo);
        await ExigirAsync(resposta, HttpStatusCode.Created);
        return await CorpoAsync(resposta);
    }

    public async Task<Guid> CriarContaAsync(string nome, long saldoInicialCentavos = 0, string moeda = "BRL") =>
        (await CriarAsync("contas", new { nome, tipo = "corrente", saldoInicialCentavos, moeda })).GetProperty("id").GetGuid();

    public async Task<JsonElement> AgirAsync(JsonElement registro, string recurso, string acao, object? corpo = null)
    {
        var resposta = await EnviarAsync(HttpMethod.Post, $"/api/{recurso}/{Id(registro)}/{acao}", Rev(registro), corpo);
        Assert.True(resposta.IsSuccessStatusCode, await resposta.Content.ReadAsStringAsync());
        return resposta.StatusCode == HttpStatusCode.NoContent ? default : await CorpoAsync(resposta);
    }

    public static Guid Id(JsonElement registro) => registro.GetProperty("id").GetGuid();

    public static long Rev(JsonElement registro) => registro.GetProperty("rev").GetInt64();

    public async Task<JsonElement> CriarTagAsync(string nome)
    {
        var resposta = await PostAsync("/api/tags", new { nome });
        await ExigirAsync(resposta, HttpStatusCode.Created);
        return await CorpoAsync(resposta);
    }

    public async Task<JsonElement> SincronizarAsync(params object[] operacoes)
    {
        var resposta = await PostAsync("/api/sync", new { operacoes });
        await ExigirAsync(resposta, HttpStatusCode.OK);
        return (await CorpoAsync(resposta)).GetProperty("resultados");
    }

    public async Task<Cliente> ConvidarAsync(Cliente convidado, string papel, object? permissoes = null)
    {
        var resposta = await PostAsync("/api/convites", new { email = convidado.Email, papel, permissoes });
        await ExigirAsync(resposta, HttpStatusCode.OK);
        var token = (await CorpoAsync(resposta)).GetProperty("token").GetString();
        await ExigirAsync(await convidado.PostAsync("/api/convites/aceitar", new { token }), HttpStatusCode.NoContent);
        return convidado;
    }

    public async Task<Cliente> RestringirAsync(ServidorTeste servidor, object permissoes, Dictionary<Guid, string> contas)
    {
        var convidado = await ConvidarAsync(await servidor.NovoCliente().CadastrarAsync(), "leitor");
        var membro = await MembroAsync(convidado.Email);
        await ExigirAsync(
            await EnviarAsync(HttpMethod.Put, $"/api/membros/{Id(membro)}", Rev(membro), new { papel = "personalizado", permissoes, contas }),
            HttpStatusCode.OK);
        return convidado;
    }

    public async Task<JsonElement> MembroAsync(string email) =>
        (await LerAsync("/api/membros")).GetProperty("itens").EnumerateArray()
            .Single(m => m.GetProperty("email").GetString() == email);

    public static Task<JsonElement> CorpoAsync(HttpResponseMessage resposta) =>
        resposta.Content.ReadFromJsonAsync<JsonElement>();

    public static async Task ExigirAsync(HttpResponseMessage resposta, HttpStatusCode status, string? codigo = null)
    {
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.StatusCode == status, $"{(int)resposta.StatusCode}: {corpo}");
        if (codigo is not null)
        {
            Assert.Equal(codigo, JsonSerializer.Deserialize<JsonElement>(corpo).GetProperty("codigo").GetString());
        }
    }
}
