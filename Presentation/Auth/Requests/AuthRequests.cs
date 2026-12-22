namespace Presentation.Auth.Requests;

public record SendOtpRequest(string PhoneNumber, string? ReferralCode = null);

public record VerifyOtpRequest(
    string PhoneNumber,
    string Code,
    string? DeviceInfo = null);