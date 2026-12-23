using System.Net;
using Api.Features.Anexos;
using Dominio.Anexos;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests;

public sealed class AnexosTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    [Fact]
    public async Task EnviaBaixaEExcluiSomenteDentroDaPastaDeDados()
    {
        var (cliente, _, lancamento) = await PrepararAsync();
        var id = Guid.CreateVersion7();
        var resposta = await cliente.AnexarAsync(lancamento, Arquivos.Pdf, "../../nota fiscal.pdf", id);
        await Cliente.ExigirAsync(resposta, HttpStatusCode.Created);
        var anexo = await Cliente.CorpoAsync(resposta);
        Assert.Equal(id, Cliente.Id(anexo));
        Assert.Equal("nota fiscal.pdf", anexo.Texto("nome"));
        Assert.Equal("application/pdf", anexo.Texto("tipoConteudo"));

        var baixado = await cliente.Http.GetAsync($"/api/anexos/{id}");
        Assert.Equal(Arquivos.Pdf, await baixado.Content.ReadAsByteArrayAsync());
        Assert.Equal("attachment", baixado.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("nosniff", Assert.Single(baixado.Headers.GetValues("X-Content-Type-Options")));
        var arquivo = Assert.Single(Directory.GetFiles(Path.Combine(servidor.PastaDados, "anexos"), id.ToString(), SearchOption.AllDirectories));
        Assert.Equal(id, Cliente.Id(Assert.Single((await LerAsync(cliente, lancamento)).GetProperty("anexos").EnumerateArray())));
        Assert.Contains(id.ToString(), (await cliente.LerAsync("/api/sync")).GetRawText(), StringComparison.Ordinal);

        await Cliente.ExigirAsync(await cliente.EnviarAsync(HttpMethod.Delete, $"/api/anexos/{id}"), HttpStatusCode.NoContent);
        await Cliente.ExigirAsync(await cliente.Http.GetAsync($"/api/anexos/{id}"), HttpStatusCode.NotFound);
        Assert.False(File.Exists(arquivo));
        Assert.Empty((await LerAsync(cliente, lancamento)).GetProperty("anexos").EnumerateArray());
    }

    [Fact]
    public async Task RecusaTipoTamanhoEQuantidade()
    {
        var (cliente, _, lancamento) = await PrepararAsync();
        await Cliente.ExigirAsync(
            await cliente.AnexarAsync(lancamento, [.. "<html>falso</html>"u8]), HttpStatusCode.BadRequest, "tipo_invalido");
        await Cliente.ExigirAsync(await cliente.AnexarAsync(lancamento, []), HttpStatusCode.BadRequest, "tamanho_invalido");
        var grande = new byte[Anexo.TamanhoMaximo + 1];
        Arquivos.Pdf.CopyTo(grande, 0);
        await Cliente.ExigirAsync(await cliente.AnexarAsync(lancamento, grande), HttpStatusCode.BadRequest, "tamanho_invalido");
        await Cliente.ExigirAsync(
            await cliente.AnexarAsync(lancamento, grande[..^1]), HttpStatusCode.Created);
        for (var i = 1; i < Anexo.MaximoPorLancamento; i++)
        {
            await cliente.AnexadoAsync(lancamento);
        }

        await Cliente.ExigirAsync(await cliente.AnexarAsync(lancamento, Arquivos.Pdf), HttpStatusCode.Conflict, "anexos_demais");
    }

    [Fact]
    public async Task RepetirOMesmoIdNaoTrocaOArquivo()
    {
        var (cliente, _, lancamento) = await PrepararAsync();
        var anexo = await cliente.AnexadoAsync(lancamento);
        var outro = await cliente.AnexarAsync(lancamento, [.. "%PDF-2.0 outro"u8], "b.pdf", Cliente.Id(anexo));
        Assert.Equal(HttpStatusCode.Conflict, outro.StatusCode);
        Assert.Equal(Arquivos.Pdf, await cliente.Http.GetByteArrayAsync($"/api/anexos/{Cliente.Id(anexo)}"));
    }

    [Fact]
    public async Task ArquivoDoLancamentoExcluidoEhLimpoPelaRotina()
    {
        var (cliente, _, lancamento) = await PrepararAsync();
        var (outro, _, mantido) = await PrepararAsync();
        var removido = Cliente.Id(await cliente.AnexadoAsync(lancamento));
        var preservado = Cliente.Id(await outro.AnexadoAsync(mantido));
        var rev = Cliente.Rev(await LerAsync(cliente, lancamento));
        await Cliente.ExigirAsync(await cliente.EnviarAsync(HttpMethod.Delete, $"/api/lancamentos/{lancamento}", rev), HttpStatusCode.NoContent);
        await Cliente.ExigirAsync(await cliente.Http.GetAsync($"/api/anexos/{removido}"), HttpStatusCode.NotFound);

        await servidor.ExecutarAsync($"DELETE FROM `{servidor.NomeBanco}`.trava_trabalho");
        Assert.True(await servidor.Services.GetRequiredService<LimpezaAnexos>().ExecutarAsync(default));
        var arquivos = Directory.GetFiles(Path.Combine(servidor.PastaDados, "anexos"), "*", SearchOption.AllDirectories).Select(Path.GetFileName).ToList();
        Assert.DoesNotContain(removido.ToString(), arquivos);
        Assert.Contains(preservado.ToString(), arquivos);
    }

    [Fact]
    public async Task OutroTenantESemPermissaoNaoAlcancamOAnexo()
    {
        var (dono, conta, lancamento) = await PrepararAsync();
        var (intruso, _, _) = await PrepararAsync();
        var anexo = Cliente.Id(await dono.AnexadoAsync(lancamento));
        await Cliente.ExigirAsync(await intruso.Http.GetAsync($"/api/anexos/{anexo}"), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await intruso.EnviarAsync(HttpMethod.Delete, $"/api/anexos/{anexo}"), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await intruso.AnexarAsync(lancamento, Arquivos.Pdf), HttpStatusCode.NotFound);
        Assert.DoesNotContain(anexo.ToString(), (await intruso.LerAsync("/api/sync")).GetRawText(), StringComparison.Ordinal);

        var outra = await dono.CriarContaAsync("Outra");
        var convidado = await dono.RestringirAsync(
            servidor, new { lancamentos = "escrita" }, new() { [outra] = "escrita" });
        await Cliente.ExigirAsync(await convidado.Http.GetAsync($"/api/anexos/{anexo}"), HttpStatusCode.NotFound);
        Assert.DoesNotContain(anexo.ToString(), (await convidado.LerAsync("/api/sync")).GetRawText(), StringComparison.Ordinal);
        var leitor = await dono.RestringirAsync(servidor, new { lancamentos = "leitura" }, new() { [conta] = "leitura" });
        await Cliente.ExigirAsync(await leitor.Http.GetAsync($"/api/anexos/{anexo}"), HttpStatusCode.OK);
        await Cliente.ExigirAsync(await leitor.EnviarAsync(HttpMethod.Delete, $"/api/anexos/{anexo}"), HttpStatusCode.Forbidden);
        await Cliente.ExigirAsync(await leitor.AnexarAsync(lancamento, Arquivos.Pdf), HttpStatusCode.Forbidden);
    }

    private static Task<System.Text.Json.JsonElement> LerAsync(Cliente cliente, Guid id) => cliente.LerAsync($"/api/lancamentos/{id}");

    private async Task<(Cliente Cliente, Guid Conta, Guid Lancamento)> PrepararAsync()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var conta = await cliente.CriarContaAsync("Banco");
        return (cliente, conta, Cliente.Id(await cliente.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-100)))));
    }
}
