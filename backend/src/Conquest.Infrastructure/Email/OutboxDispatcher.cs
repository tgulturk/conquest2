using Conquest.Application;
using Conquest.Infrastructure.Persistence;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Conquest.Infrastructure.Email;

internal sealed class OutboxDispatcher(
    ConquestDbContext db,
    IOptions<EmailOptions> options,
    TimeProvider time,
    ILogger<OutboxDispatcher> logger) : IOutboxDispatcher
{
    private const int BatchSize = 20;
    private const int MaxAttempts = 10;

    public async Task DispatchPendingAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            return;
        }

        var now = time.GetUtcNow();
        var pending = await db.OutboxEmails
            .Where(e => e.SentAt == null && e.NextAttemptAt <= now && e.Attempts < MaxAttempts)
            .OrderBy(e => e.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var item in pending)
        {
            try
            {
                await SendAsync(settings, item, cancellationToken);
                item.SentAt = time.GetUtcNow();
                item.Body = "";
                item.LastError = null;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                item.Attempts++;
                item.NextAttemptAt = time.GetUtcNow() + TimeSpan.FromSeconds(Math.Pow(2, item.Attempts) * 5);
                item.LastError = exception.Message;
                logger.LogWarning(exception, "E-mail {EmailId} could not be sent (attempt {Attempt})", item.Id, item.Attempts);
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static async Task SendAsync(EmailOptions settings, OutboxEmail item, CancellationToken cancellationToken)
    {
        using var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(settings.From));
        message.To.Add(MailboxAddress.Parse(item.To));
        message.Subject = item.Subject;
        message.Body = new TextPart("plain") { Text = item.Body };

        using var client = new SmtpClient();
        await client.ConnectAsync(
            settings.Host,
            settings.Port,
            settings.UseTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None,
            cancellationToken);

        if (!string.IsNullOrEmpty(settings.UserName))
        {
            await client.AuthenticateAsync(settings.UserName, settings.Password ?? "", cancellationToken);
        }

        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}
