using System.Net;
using System.Text.Json;
using Dominio.Comum;

namespace Api.Features.Ia;

/// <summary>Chamada ao Gemini. A chave vai no cabeçalho, nunca na URL, para não aparecer em log.</summary>
public sealed class ClienteIa(HttpClient http, IConfiguration configuracao)
{
    private const string ModeloPadrao = "gemini-flash-latest";

    public async Task<string> GerarAsync(string chave, string instrucao, string dados, CancellationToken cancelamento)
    {
        var modelo = configuracao["IA_MODELO"] is { Length: > 0 } escolhido ? escolhido : ModeloPadrao;
        using var pedido = new HttpRequestMessage(HttpMethod.Post, $"models/{Uri.EscapeDataString(modelo)}:generateContent")
        {
            Content = JsonContent.Create(new
            {
                systemInstruction = new { parts = new[] { new { text = instrucao } } },
                contents = new[] { new { parts = new[] { new { text = dados } } } },
                generationConfig = new { responseMimeType = "application/json" },
            }),
        };
        pedido.Headers.Add("x-goog-api-key", chave);

        try
        {
            using var resposta = await http.SendAsync(pedido, cancelamento);
            if (resposta.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                throw ErroAplicacao.Invalido("chave_recusada", "O Google recusou a chave. Confira se ela está certa e ativa");
            }

            if (resposta.StatusCode == HttpStatusCode.TooManyRequests)
            {
                throw new ErroAplicacao(
                    TipoErro.MuitasTentativas, "limite_da_ia", "O limite de uso da sua chave acabou. Tente mais tarde");
            }

            resposta.EnsureSuccessStatusCode();
            using var corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(cancelamento));
            var partes = corpo.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts");
            return string.Concat(partes.EnumerateArray()
                .Select(p => p.TryGetProperty("text", out var texto) ? texto.GetString() : null));
        }
        catch (Exception erro) when (erro is HttpRequestException or JsonException or KeyNotFoundException
            or IndexOutOfRangeException or InvalidOperationException
            || (erro is TaskCanceledException && !cancelamento.IsCancellationRequested))
        {
            throw Indisponivel();
        }
    }

    public static ErroAplicacao Indisponivel() =>
        new(TipoErro.Indisponivel, "ia_indisponivel", "A IA do Google não respondeu. Tente de novo em instantes");
}
