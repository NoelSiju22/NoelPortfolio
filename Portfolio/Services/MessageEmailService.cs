using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using Portfolio.Models;

namespace Portfolio.Services;

public sealed class MessageEmailService(
    IOptions<SmtpSettings> options,
    ILogger<MessageEmailService> logger)
{
    private readonly SmtpSettings _settings = options.Value;

    public async Task NotifyOwnerAsync(Conversation conversation, ChatMessage message, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_settings.Host)
            || string.IsNullOrWhiteSpace(_settings.UserName)
            || string.IsNullOrWhiteSpace(_settings.Password)
            || string.IsNullOrWhiteSpace(_settings.FromAddress)
            || string.IsNullOrWhiteSpace(_settings.ToAddress))
        {
            logger.LogWarning("Message email notification skipped because SMTP settings are incomplete.");
            return;
        }

        var email = new MimeMessage();
        email.From.Add(MailboxAddress.Parse(_settings.FromAddress));
        email.To.Add(MailboxAddress.Parse(_settings.ToAddress));
        email.Subject = $"You have received a message from {conversation.VisitorName} on your portfolio";
        email.Body = new TextPart("plain")
        {
            Text = $"{conversation.VisitorName} sent you a message on your portfolio.\n\n{message.Body}\n\nSign in to your portfolio owner inbox to reply."
        };

        try
        {
            using var client = new SmtpClient();
            await client.ConnectAsync(_settings.Host, _settings.Port, SecureSocketOptions.StartTls, cancellationToken);
            await client.AuthenticateAsync(_settings.UserName, _settings.Password, cancellationToken);
            await client.SendAsync(email, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
        }
        catch (Exception exception)
        {
            // The message has already been saved; an email outage must not discard it.
            logger.LogError(exception, "Unable to send portfolio message notification email.");
        }
    }
}
