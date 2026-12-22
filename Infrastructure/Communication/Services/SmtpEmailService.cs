using System.Net;
using System.Net.Mail;
using Application.Notification.Contracts;
using Infrastructure.Communication.Options;

namespace Infrastructure.Communication.Services;

public sealed class SmtpEmailService(
    IOptions<SmtpOptions> options,
    IAuditService auditService) : IEmailService
{
    private readonly SmtpOptions _options = options.Value;

    public async Task<bool> SendEmailAsync(
        string to,
        string subject,
        string body,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(to) || !MailAddress.TryCreate(to, out var recipient))
        {
            await auditService.LogWarningAsync("[Email] Invalid recipient address.", ct);
            return false;
        }

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(_options.FromEmail, _options.FromName),
                Subject = subject,
                Body = body,
                IsBodyHtml = false
            };
            message.To.Add(recipient);

            using var client = new SmtpClient(_options.Host, _options.Port)
            {
                EnableSsl = _options.EnableSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false
            };

            if (!string.IsNullOrWhiteSpace(_options.Username))
                client.Credentials = new NetworkCredential(_options.Username, _options.Password);

            await client.SendMailAsync(message, ct);
            return true;
        }
        catch (Exception ex)
        {
            await auditService.LogErrorAsync(
                $"[Email] Delivery failed: {ex.GetType().Name}",
                ct);
            return false;
        }
    }
}
