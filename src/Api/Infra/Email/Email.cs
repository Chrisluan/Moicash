using System.Globalization;
using System.Threading.Channels;
using Dominio.Comum;
using MailKit;
using MailKit.Net.Smtp;
using MimeKit;

namespace Api.Infra.Email;

public sealed record MensagemEmail(string Para, string Assunto, string Texto);

public interface IEnviadorEmail
{
    string? UrlApp { get; }

    void Enfileirar(MensagemEmail mensagem);
}

public sealed record ConfiguracaoSmtp(string Servidor, int Porta, string? Usuario, string? Senha, string Remetente, string UrlApp)
{
    public static ConfiguracaoSmtp? Ler(IConfiguration configuracao)
    {
        var servidor = configuracao["SMTP_HOST"];
        var remetente = configuracao["SMTP_FROM"];
        var url = configuracao["APP_URL"];
        if (string.IsNullOrEmpty(servidor) || string.IsNullOrEmpty(remetente) || string.IsNullOrEmpty(url))
        {
            return null;
        }

        var porta = int.TryParse(configuracao["SMTP_PORT"], CultureInfo.InvariantCulture, out var valor) ? valor : 587;
        return new(servidor, porta, configuracao["SMTP_USER"], configuracao["SMTP_PASS"], remetente, url.TrimEnd('/'));
    }
}

public sealed class EnviadorDesligado : IEnviadorEmail
{
    public string? UrlApp => null;

    public void Enfileirar(MensagemEmail mensagem) =>
        throw new ErroAplicacao(TipoErro.Indisponivel, "email_desligado", "O envio de e-mail não está configurado");
}

public sealed partial class EnviadorSmtp(ConfiguracaoSmtp smtp, ILogger<EnviadorSmtp> log) : BackgroundService, IEnviadorEmail
{
    private const int Tentativas = 3;
    private const int CapacidadeFila = 500;

    private readonly Channel<MensagemEmail> fila = Channel.CreateBounded<MensagemEmail>(CapacidadeFila);

    public string? UrlApp => smtp.UrlApp;

    public void Enfileirar(MensagemEmail mensagem)
    {
        if (!fila.Writer.TryWrite(mensagem))
        {
            throw new ErroAplicacao(TipoErro.Indisponivel, "email_indisponivel", "Tente novamente em instantes");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var mensagem in fila.Reader.ReadAllAsync(stoppingToken))
        {
            await EnviarComRepeticaoAsync(mensagem, stoppingToken);
        }
    }

    private async Task EnviarComRepeticaoAsync(MensagemEmail mensagem, CancellationToken cancelamento)
    {
        for (var tentativa = 1; tentativa <= Tentativas; tentativa++)
        {
            try
            {
                await EnviarAsync(mensagem, cancelamento);
                return;
            }
            catch (Exception erro) when (erro is not OperationCanceledException)
            {
                RegistrarFalha(log, tentativa, erro);
                await Task.Delay(TimeSpan.FromSeconds(tentativa * 5), cancelamento);
            }
        }
    }

    private async Task EnviarAsync(MensagemEmail mensagem, CancellationToken cancelamento)
    {
        using var email = new MimeMessage();
        email.From.Add(MailboxAddress.Parse(smtp.Remetente));
        email.To.Add(MailboxAddress.Parse(mensagem.Para));
        email.Subject = mensagem.Assunto;
        email.Body = new TextPart("plain") { Text = mensagem.Texto };
        using var cliente = new SmtpClient();
        await cliente.ConnectAsync(smtp.Servidor, smtp.Porta, cancellationToken: cancelamento);
        if (!string.IsNullOrEmpty(smtp.Usuario))
        {
            await cliente.AuthenticateAsync(smtp.Usuario, smtp.Senha ?? string.Empty, cancelamento);
        }

        await cliente.SendAsync(new SendRequest(email), cancelamento);
        await cliente.DisconnectAsync(true, cancelamento);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Falha ao enviar e-mail, tentativa {Tentativa}")]
    private static partial void RegistrarFalha(ILogger log, int tentativa, Exception erro);
}

public static class RegistroEmail
{
    public static void AdicionarEmail(this IServiceCollection servicos, IConfiguration configuracao)
    {
        if (ConfiguracaoSmtp.Ler(configuracao) is not { } smtp)
        {
            servicos.AddSingleton<IEnviadorEmail, EnviadorDesligado>();
            return;
        }

        servicos.AddSingleton(smtp);
        servicos.AddSingleton<EnviadorSmtp>();
        servicos.AddSingleton<IEnviadorEmail>(s => s.GetRequiredService<EnviadorSmtp>());
        servicos.AddHostedService(s => s.GetRequiredService<EnviadorSmtp>());
    }
}
