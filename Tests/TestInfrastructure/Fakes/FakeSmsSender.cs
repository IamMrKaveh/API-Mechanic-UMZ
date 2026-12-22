using Application.Communication.Contracts;
using Domain.Security.ValueObjects;
using Domain.User.ValueObjects;

namespace Tests.TestInfrastructure.Fakes;

public sealed class FakeSmsSender : ISmsService
{
    private readonly Dictionary<string, string> _codesByPhone = [];
    private readonly List<(string PhoneNumber, string Code)> _sent = [];

    public IReadOnlyList<(string PhoneNumber, string Code)> Sent => _sent;

    public Task<bool> SendOtpSMSAsync(
        PhoneNumber phoneNumber,
        OtpCode code,
        CancellationToken ct = default)
    {
        _codesByPhone[phoneNumber.Value] = code.Value;
        _sent.Add((phoneNumber.Value, code.Value));
        return Task.FromResult(true);
    }

    public Task<bool> SendSmsAsync(
        PhoneNumber phoneNumber,
        string message,
        CancellationToken ct = default)
    {
        _sentMessages.Add((phoneNumber.Value, message));
        return Task.FromResult(true);
    }

    private readonly List<(string PhoneNumber, string Message)> _sentMessages = [];

    public IReadOnlyList<(string PhoneNumber, string Message)> SentMessages => _sentMessages;

    public string? GetLastCode(string phoneNumber) =>
        _codesByPhone.TryGetValue(phoneNumber, out var code) ? code : null;

    public void Clear()
    {
        _codesByPhone.Clear();
        _sent.Clear();
        _sentMessages.Clear();
    }
}
