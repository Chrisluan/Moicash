using System.Net;
using System.Text.Json;
using Api.Infra.Seguranca;
using Dominio.Acesso;
using Dominio.Cadastros;
using Dominio.Comum;

namespace Api.Features.Consultas;

public sealed record EmpresaEncontrada(string Nome, string? Email, string? Telefone, string? Endereco);

public sealed record EnderecoEncontrado(string Endereco);

public sealed class ConsultasPublicas(HttpClient http, SessaoAtual sessao)
{
    private const int TamanhoCep = 8;

    public async Task<EmpresaEncontrada> EmpresaAsync(string cnpj, CancellationToken cancelamento)
    {
        var documento = Documento.Normalizar(cnpj);
        if (documento?.Length != Documento.TamanhoCnpj)
        {
            throw ErroAplicacao.Invalido("documento_invalido", "Informe um CNPJ");
        }

        var dados = await LerAsync($"cnpj/v1/{documento}", "Não encontramos este CNPJ", cancelamento);
        var rua = string.Join(' ', new[] { Texto(dados, "descricao_tipo_de_logradouro"), Texto(dados, "logradouro") }.OfType<string>());
        return new EmpresaEncontrada(
            Limitar(Texto(dados, "razao_social"), Cadastro.TamanhoNomePadrao) ?? throw Indisponivel(),
            Limitar(Texto(dados, "email")?.ToLowerInvariant(), Contato.TamanhoEmail),
            Limitar(Texto(dados, "ddd_telefone_1"), Contato.TamanhoTelefone),
            Limitar(
                Juntar(rua, Texto(dados, "numero"), Texto(dados, "complemento"), Texto(dados, "bairro"), Texto(dados, "municipio"), Texto(dados, "uf"), Texto(dados, "cep")),
                Contato.TamanhoEndereco));
    }

    public async Task<EnderecoEncontrado> CepAsync(string cep, CancellationToken cancelamento)
    {
        var numero = string.Concat(cep.Where(char.IsAsciiDigit));
        if (numero.Length != TamanhoCep)
        {
            throw ErroAplicacao.Invalido("cep_invalido", "Informe um CEP com 8 números");
        }

        var dados = await LerAsync($"cep/v2/{numero}", "Não encontramos este CEP", cancelamento);
        return new EnderecoEncontrado(
            Limitar(
                Juntar(Texto(dados, "street"), Texto(dados, "neighborhood"), Texto(dados, "city"), Texto(dados, "state"), numero),
                Contato.TamanhoEndereco)!);
    }

    private static string? Texto(JsonElement dados, string campo) =>
        dados.TryGetProperty(campo, out var valor) && valor.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(valor.GetString())
            ? valor.GetString()!.Trim()
            : null;

    private static string? Juntar(params string?[] partes)
    {
        var texto = string.Join(", ", partes.Where(p => !string.IsNullOrEmpty(p)));
        return texto.Length == 0 ? null : texto;
    }

    private static string? Limitar(string? texto, int tamanho) => texto?.Length > tamanho ? texto[..tamanho] : texto;

    private static ErroAplicacao Indisponivel() =>
        new(TipoErro.Indisponivel, "consulta_indisponivel", "A consulta não respondeu. Preencha os dados ou tente mais tarde");

    private async Task<JsonElement> LerAsync(string caminho, string naoEncontrado, CancellationToken cancelamento)
    {
        sessao.Exigir(Modulo.Cadastros, NivelAcesso.Escrita);
        if (http.BaseAddress is null)
        {
            throw new ErroAplicacao(TipoErro.Indisponivel, "consulta_desligada", "A consulta de CNPJ e CEP não está configurada");
        }

        try
        {
            using var resposta = await http.GetAsync(new Uri(caminho, UriKind.Relative), cancelamento);
            if (resposta.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
            {
                throw ErroAplicacao.Invalido("consulta_sem_resultado", naoEncontrado);
            }

            resposta.EnsureSuccessStatusCode();
            var dados = await resposta.Content.ReadFromJsonAsync<JsonElement>(cancelamento);
            return dados.ValueKind == JsonValueKind.Object ? dados : throw Indisponivel();
        }
        catch (Exception erro) when (erro is HttpRequestException or JsonException
            || (erro is TaskCanceledException && !cancelamento.IsCancellationRequested))
        {
            throw Indisponivel();
        }
    }
}

public static class Endpoints
{
    private const int TamanhoMaximo = 1024 * 1024;

    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(8);

    public static void AdicionarConsultas(this IServiceCollection servicos) =>
        servicos.AddHttpClient<ConsultasPublicas>((provedor, http) =>
        {
            var url = provedor.GetRequiredService<IConfiguration>()["BRASILAPI_URL"];
            http.BaseAddress = string.IsNullOrWhiteSpace(url) ? null : new Uri(url.TrimEnd('/') + "/");
            http.Timeout = Limite;
            http.MaxResponseContentBufferSize = TamanhoMaximo;
        });

    public static void MapearConsultas(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/consultas").WithTags("Consultas");
        grupo.MapGet("/cnpj/{cnpj}", async (string cnpj, ConsultasPublicas consultas, CancellationToken cancelamento) =>
            TypedResults.Ok(await consultas.EmpresaAsync(cnpj, cancelamento)));
        grupo.MapGet("/cep/{cep}", async (string cep, ConsultasPublicas consultas, CancellationToken cancelamento) =>
            TypedResults.Ok(await consultas.CepAsync(cep, cancelamento)));
    }
}
