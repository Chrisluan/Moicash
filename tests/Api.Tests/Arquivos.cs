using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Api.Tests;

public static class Arquivos
{
    public static readonly byte[] Pdf = [.. "%PDF-1.7 conteudo de teste"u8];

    public static Task<HttpResponseMessage> AnexarAsync(
        this Cliente cliente,
        Guid lancamentoId,
        byte[] conteudo,
        string nome = "recibo.pdf",
        Guid? id = null)
    {
        var arquivo = new ByteArrayContent(conteudo);
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("text/html");
        var corpo = new MultipartFormDataContent { { arquivo, "arquivo", nome } };
        if (id is { } informado)
        {
            corpo.Add(new StringContent(informado.ToString()), "anexoId");
        }

        return cliente.Http.PostAsync($"/api/lancamentos/{lancamentoId}/anexos", corpo);
    }

    public static async Task<JsonElement> AnexadoAsync(this Cliente cliente, Guid lancamentoId, string nome = "recibo.pdf")
    {
        var resposta = await cliente.AnexarAsync(lancamentoId, Pdf, nome);
        await Cliente.ExigirAsync(resposta, HttpStatusCode.Created);
        return await Cliente.CorpoAsync(resposta);
    }
}
