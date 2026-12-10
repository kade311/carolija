using System.Net;
using System.Net.Mail;
using System.Threading.Channels;

namespace carolijaAPI.Services
{
    public record EmailMessage(IReadOnlyList<string> To, string Subject, string HtmlBody, string? ReplyTo = null);

    /// <summary>
    /// SMTP podešavanja (npr. Gmail s "App password"). Bez Username/Password slanje je isključeno.
    /// Email:SmtpHost, Email:SmtpPort, Email:Username, Email:Password, Email:FromAddress, Email:FromName,
    /// Email:AdminRecipients (lista; podrazumijevano Seed:AdminEmails), Email:SiteUrl.
    /// </summary>
    public class EmailOptions
    {
        public string SmtpHost { get; set; } = "smtp.gmail.com";
        public int SmtpPort { get; set; } = 587;
        public string? Username { get; set; }
        public string? Password { get; set; }
        public string? FromAddress { get; set; }
        public string FromName { get; set; } = "Čarolija";
        public string[] AdminRecipients { get; set; } = [];
        public string SiteUrl { get; set; } = "https://carolija.dirkamusija.workers.dev";

        public bool IsConfigured => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password);
        public string From => string.IsNullOrWhiteSpace(FromAddress) ? Username! : FromAddress!;
    }

    /// <summary>
    /// Red za slanje: kontroler samo stavi poruku u red i odmah odgovori kupcu,
    /// a slanje (s ponovnim pokušajima) radi pozadinski servis.
    /// </summary>
    public class EmailQueue
    {
        private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(
            new BoundedChannelOptions(500) { FullMode = BoundedChannelFullMode.DropOldest });

        public bool TryEnqueue(EmailMessage message) => _channel.Writer.TryWrite(message);
        public ChannelReader<EmailMessage> Reader => _channel.Reader;
    }

    public class EmailSenderService : BackgroundService
    {
        private readonly EmailQueue _queue;
        private readonly EmailOptions _options;
        private readonly ILogger<EmailSenderService> _logger;

        public EmailSenderService(EmailQueue queue, Microsoft.Extensions.Options.IOptions<EmailOptions> options, ILogger<EmailSenderService> logger)
        {
            _queue = queue;
            _options = options.Value;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.IsConfigured)
            {
                _logger.LogInformation("Email nije konfigurisan (Email:Username/Password) — obavijesti se neće slati.");
            }

            await foreach (var message in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                if (!_options.IsConfigured || message.To.Count == 0) continue;

                for (var attempt = 1; attempt <= 3; attempt++)
                {
                    try
                    {
                        await SendAsync(message, stoppingToken);
                        break;
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogWarning(ex, "Slanje emaila \"{Subject}\" nije uspjelo (pokušaj {Attempt}/3)", message.Subject, attempt);
                        if (attempt < 3) await Task.Delay(TimeSpan.FromSeconds(10 * attempt), stoppingToken);
                    }
                }
            }
        }

        private async Task SendAsync(EmailMessage message, CancellationToken ct)
        {
            using var mail = new MailMessage
            {
                From = new MailAddress(_options.From, _options.FromName),
                Subject = message.Subject,
                Body = message.HtmlBody,
                IsBodyHtml = true,
                BodyEncoding = System.Text.Encoding.UTF8,
                SubjectEncoding = System.Text.Encoding.UTF8
            };
            foreach (var to in message.To) mail.To.Add(to);
            if (!string.IsNullOrWhiteSpace(message.ReplyTo)) mail.ReplyToList.Add(message.ReplyTo);

            using var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(_options.Username, _options.Password),
                Timeout = 30000
            };
            await client.SendMailAsync(mail, ct);
        }
    }
}
