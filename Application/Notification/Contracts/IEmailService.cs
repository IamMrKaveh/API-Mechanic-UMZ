namespace Application.Notification.Contracts;

public interface IEmailService
{
    Task<bool> SendEmailAsync(
        string to,
        string subject,
        string body,
        CancellationToken ct = default);
}
