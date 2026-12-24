using System.Globalization;
using Api.Infra.Trabalhos;
using Dados;
using Dominio.Investimentos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Investimentos;

public sealed record PontoIndice(string Data, string Valor);

public sealed class FonteIndices(HttpClient http, FinancasContexto contexto, TimeProvider relogio)
{
    private const int AnosAtras = 10;

    public async Task AtualizarAsync(string codigo, int serie, CancellationToken cancelamento)
    {
        if (http.BaseAddress is null)
        {
            return;
        }

        var hoje = DateOnly.FromDateTime(relogio.GetUtcNow().UtcDateTime);
        var ultimo = await contexto.IndicesMensais.Where(i => i.Codigo == codigo).MaxAsync(i => (DateOnly?)i.Mes, cancelamento);
        var desde = ultimo ?? new DateOnly(hoje.Year - AnosAtras, 1, 1);
        var caminho = string.Create(
            CultureInfo.InvariantCulture, $"bcdata.sgs.{serie}/dados?formato=json&dataInicial={desde:dd/MM/yyyy}&dataFinal={hoje:dd/MM/yyyy}");
        var pontos = await http.GetFromJsonAsync<List<PontoIndice>>(new Uri(caminho, UriKind.Relative), cancelamento) ?? [];
        var atuais = await contexto.IndicesMensais.Where(i => i.Codigo == codigo && i.Mes >= desde).ToDictionaryAsync(i => i.Mes, cancelamento);
        foreach (var ponto in pontos)
        {
            var mes = DateOnly.ParseExact(ponto.Data, "dd/MM/yyyy", CultureInfo.InvariantCulture);
            var indice = atuais.GetValueOrDefault(mes) ?? contexto.IndicesMensais.Add(new IndiceMensal { Codigo = codigo, Mes = mes }).Entity;
            indice.Percentual = decimal.Parse(ponto.Valor, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        }

        await contexto.SaveChangesAsync(cancelamento);
    }
}

public sealed class RotinaIndices(IServiceScopeFactory escopos, TimeProvider relogio, ILogger<RotinaIndices> log) : Rotina(escopos, relogio, log)
{
    public const string Cdi = "cdi";
    public const string Ipca = "ipca";

    private const int SerieCdi = 4391;
    private const int SerieIpca = 433;

    protected override string Nome => "indices";

    protected override TimeSpan Reserva => TimeSpan.FromHours(12);

    protected override async Task PrepararAsync(IServiceProvider servicos, CancellationToken cancelamento)
    {
        var fonte = servicos.GetRequiredService<FonteIndices>();
        await fonte.AtualizarAsync(Cdi, SerieCdi, cancelamento);
        await fonte.AtualizarAsync(Ipca, SerieIpca, cancelamento);
    }

    protected override Task<List<Guid>> TenantsAsync(IServiceProvider servicos, CancellationToken cancelamento) => Task.FromResult(new List<Guid>());

    protected override Task ExecutarNoTenantAsync(IServiceProvider servicos, Guid tenantId, CancellationToken cancelamento) => Task.CompletedTask;
}
