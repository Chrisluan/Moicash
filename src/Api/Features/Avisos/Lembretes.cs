using System.Globalization;
using System.Text;
using Api.Features.Relatorios;
using Api.Infra;
using Api.Infra.Email;
using Api.Infra.Seguranca;
using Api.Infra.Trabalhos;
using Dados;
using Dominio.Acesso;
using Dominio.Avisos;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Avisos;

public sealed class GeradorLembretes(
    FinancasContexto contexto,
    SessaoAtual sessao,
    CalendarioTenant calendario,
    ServicoPendencias pendencias,
    IEnviadorEmail email)
{
    private const int MaximoLinhas = 10;
    private const int TamanhoDescricao = 80;

    private static readonly CultureInfo Brasil = CultureInfo.GetCultureInfo("pt-BR");

    public async Task GerarAsync(CancellationToken cancelamento)
    {
        var agora = await calendario.AgoraAsync(cancelamento);
        var hoje = DateOnly.FromDateTime(agora);
        var membros = await contexto.Membros.AsNoTracking()
            .Where(m => !contexto.Notificacoes.Any(n => n.MembroId == m.Id && n.Tipo == TipoNotificacao.Vencimentos && n.Data == hoje))
            .ToListAsync(cancelamento);
        var preferencias = await contexto.Preferencias.AsNoTracking().ToDictionaryAsync(p => p.MembroId, cancelamento);
        foreach (var membro in membros)
        {
            var preferencia = preferencias.GetValueOrDefault(membro.Id) ?? new Preferencia();
            sessao.AssumirMembro(membro);
            if (preferencia.AvisarVencimentos
                && agora.Hour >= preferencia.Hora
                && sessao.Nivel(Modulo.Lancamentos) >= NivelAcesso.Leitura)
            {
                await AvisarAsync(membro, preferencia, hoje, cancelamento);
            }
        }
    }

    private async Task AvisarAsync(Membro membro, Preferencia preferencia, DateOnly hoje, CancellationToken cancelamento)
    {
        var ate = hoje.AddDays(preferencia.AntecedenciaDias);
        var pagina = await pendencias.ListarAsync(new ConsultaPendencias(ate, null, null, MaximoLinhas), cancelamento);
        if (pagina.Itens.Count == 0)
        {
            return;
        }

        var notificacao = new Notificacao
        {
            Id = Guid.CreateVersion7(),
            MembroId = membro.Id,
            Tipo = TipoNotificacao.Vencimentos,
            Data = hoje,
            Titulo = Titulo(pagina, ate),
            Texto = Texto(pagina),
        };
        contexto.Notificacoes.Add(notificacao);
        await contexto.SaveChangesAsync(cancelamento);
        if (preferencia.AvisarPorEmail && email.UrlApp is { } url)
        {
            await EnviarAsync(membro, notificacao, url, cancelamento);
        }
    }

    private async Task EnviarAsync(Membro membro, Notificacao notificacao, string url, CancellationToken cancelamento)
    {
        var endereco = await contexto.Usuarios
            .Where(u => u.Id == membro.UsuarioId && u.EmailConfirmadoEm != null)
            .Select(u => u.Email)
            .SingleOrDefaultAsync(cancelamento);
        if (endereco is not null)
        {
            email.Enfileirar(new MensagemEmail(
                endereco, notificacao.Titulo, $"{notificacao.Texto}\n\nVeja tudo em {url}/relatorios/pendencias"));
        }
    }

    private static string Titulo(Pendencias pagina, DateOnly ate)
    {
        var vencidas = pagina.Totais.Sum(t => t.QuantidadeVencidas);
        var aVencer = pagina.Totais.Sum(t => t.QuantidadeAVencer);
        var partes = new List<string>();
        if (vencidas > 0)
        {
            partes.Add(vencidas == 1 ? "1 pendência vencida" : $"{vencidas} pendências vencidas");
        }

        if (aVencer > 0)
        {
            partes.Add($"{aVencer} a vencer até {ate.ToString("dd/MM", CultureInfo.InvariantCulture)}");
        }

        return string.Join(" e ", partes);
    }

    private static string Texto(Pendencias pagina)
    {
        var texto = new StringBuilder();
        foreach (var linha in pagina.Itens)
        {
            var descricao = linha.Descricao.Length > TamanhoDescricao ? $"{linha.Descricao[..TamanhoDescricao]}…" : linha.Descricao;
            var valor = (Math.Abs(linha.ValorCentavos) / 100m).ToString("N2", Brasil);
            var acao = linha.ValorCentavos < 0 ? "pagar" : "receber";
            texto.Append(CultureInfo.InvariantCulture, $"{linha.Data:dd/MM} {descricao}: {acao} {linha.Moeda} {valor}\n");
        }

        return (pagina.Proximo is null ? texto : texto.Append("E mais pendências no relatório")).ToString().TrimEnd();
    }
}

public sealed class RotinaLembretes(IServiceScopeFactory escopos, TimeProvider relogio, ILogger<RotinaLembretes> log)
    : Rotina(escopos, relogio, log)
{
    protected override string Nome => "lembretes";

    protected override TimeSpan Reserva => TimeSpan.FromMinutes(25);

    protected override Task<List<Guid>> TenantsAsync(IServiceProvider servicos, CancellationToken cancelamento) =>
        servicos.GetRequiredService<ConsultasGlobais>().TenantsComVencimentoAsync(
            DateOnly.FromDateTime(Relogio.GetUtcNow().UtcDateTime).AddDays(Preferencia.MaximoAntecedencia + 1), cancelamento);

    protected override Task ExecutarNoTenantAsync(IServiceProvider servicos, Guid tenantId, CancellationToken cancelamento) =>
        servicos.GetRequiredService<GeradorLembretes>().GerarAsync(cancelamento);
}
