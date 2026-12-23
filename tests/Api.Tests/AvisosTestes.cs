using System.Net;
using System.Text.Json;
using Api.Features.Avisos;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests;

public sealed class AvisosTestes(ServidorTeste servidor) : IClassFixture<ServidorTeste>
{
    [Fact]
    public async Task PreferenciasTemPadraoEUsamRev()
    {
        var cliente = await servidor.NovoCliente().CadastrarAsync();
        var padrao = await cliente.LerAsync("/api/preferencias");
        Assert.Equal(0, Cliente.Rev(padrao));
        Assert.Equal(7, padrao.GetProperty("painel").GetArrayLength());
        var salvas = await SalvarAsync(cliente, 0, 7, false, ["metas", "saldos", "ganhos"]);
        Assert.Equal(["metas", "saldos", "ganhos"], salvas.GetProperty("painel").EnumerateArray().Select(q => q.GetString()));
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, "/api/preferencias", 0, Preferencias(9, false, [])), HttpStatusCode.PreconditionFailed);
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, "/api/preferencias", Cliente.Rev(salvas), Preferencias(24, false, [])), HttpStatusCode.BadRequest, "aviso_invalido");
        await Cliente.ExigirAsync(
            await cliente.EnviarAsync(HttpMethod.Put, "/api/preferencias", Cliente.Rev(salvas), Preferencias(1, false, ["metas", "metas"])),
            HttpStatusCode.BadRequest,
            "painel_invalido");
        Assert.Equal(7, (await (await servidor.NovoCliente().CadastrarAsync()).LerAsync("/api/preferencias")).GetProperty("painel").GetArrayLength());
    }

    [Fact]
    public async Task LembreteSaiUmaVezPorDiaRespeitandoContaTenantEPreferencia()
    {
        var dono = await servidor.NovoCliente().CadastrarAsync();
        var vazio = await servidor.NovoCliente().CadastrarAsync();
        var desligado = await servidor.NovoCliente().CadastrarAsync();
        var conta = await dono.CriarContaAsync("Banco");
        var outra = await dono.CriarContaAsync("Outra");
        await dono.CriarAsync("lancamentos", Lancar.Dados(conta, Lancar.Item(-12_345), Lancar.Hoje.AddDays(-2), descricao: "Aluguel"));
        await desligado.CriarAsync("lancamentos", Lancar.Dados(await desligado.CriarContaAsync("C"), Lancar.Item(-1)));
        var restrito = await dono.RestringirAsync(servidor, new { lancamentos = "leitura" }, new() { [outra] = "leitura" });
        await SalvarAsync(dono, 0, 0, true, []);
        await SalvarAsync(vazio, 0, 0, true, []);
        await SalvarAsync(restrito, 0, 0, true, []);
        await Cliente.ExigirAsync(
            await desligado.EnviarAsync(HttpMethod.Put, "/api/preferencias", 0, Preferencias(0, true, [], false)), HttpStatusCode.OK);
        await servidor.ExecutarAsync($"UPDATE `{servidor.NomeBanco}`.usuario SET email_confirmado_em = UTC_TIMESTAMP() WHERE email = '{dono.Email}'");

        await RodarAsync();
        await RodarAsync();
        var pagina = await dono.LerAsync("/api/notificacoes");
        var aviso = Assert.Single(pagina.GetProperty("itens").EnumerateArray());
        Assert.Equal("1 pendência vencida", aviso.Texto("titulo"));
        Assert.Contains("Aluguel: pagar BRL 123,45", aviso.Texto("texto"), StringComparison.Ordinal);
        Assert.Equal(1, pagina.GetProperty("naoLidas").GetInt32());
        Assert.Equal(1, servidor.Emails.Contar(dono.Email, "Aluguel"));
        foreach (var outro in new[] { vazio, restrito, desligado })
        {
            Assert.Empty((await outro.LerAsync("/api/notificacoes")).GetProperty("itens").EnumerateArray());
        }

        var rota = $"/api/notificacoes/{Cliente.Id(aviso)}/ler";
        await Cliente.ExigirAsync(await vazio.PostAsync(rota), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await restrito.PostAsync(rota), HttpStatusCode.NotFound);
        await Cliente.ExigirAsync(await vazio.PostAsync("/api/notificacoes/ler-todas"), HttpStatusCode.NoContent);
        await Cliente.ExigirAsync(await restrito.PostAsync("/api/notificacoes/ler-todas"), HttpStatusCode.NoContent);
        Assert.Equal(1, (await dono.LerAsync("/api/notificacoes")).GetProperty("naoLidas").GetInt32());
        await Cliente.ExigirAsync(await dono.PostAsync(rota), HttpStatusCode.NoContent);
        Assert.Equal(0, (await dono.LerAsync("/api/notificacoes")).GetProperty("naoLidas").GetInt32());
        Assert.DoesNotContain("Aluguel: pagar", (await dono.LerAsync("/api/auditoria")).GetRawText(), StringComparison.Ordinal);
    }

    private static object Preferencias(int hora, bool avisarPorEmail, string[] painel, bool avisarVencimentos = true) =>
        new { painel, avisarVencimentos, avisarPorEmail, antecedenciaDias = 1, hora };

    private static async Task<JsonElement> SalvarAsync(Cliente cliente, long rev, int hora, bool avisarPorEmail, string[] painel)
    {
        var resposta = await cliente.EnviarAsync(HttpMethod.Put, "/api/preferencias", rev, Preferencias(hora, avisarPorEmail, painel));
        await Cliente.ExigirAsync(resposta, HttpStatusCode.OK);
        return await Cliente.CorpoAsync(resposta);
    }

    private async Task RodarAsync()
    {
        await servidor.ExecutarAsync($"DELETE FROM `{servidor.NomeBanco}`.trava_trabalho");
        Assert.True(await servidor.Services.GetRequiredService<RotinaLembretes>().ExecutarAsync(default));
    }
}
