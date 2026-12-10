namespace Application.Auth.Features.Shared;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public int OtpExpirationMinutes { get; init; } = 5;
    public int OtpLength { get; init; } = 6;
    public int MaxFailedOtpAttempts { get; init; } = 5;
    public int OtpRateLimitWindowMinutes { get; init; } = 10;
    public int MaxOtpPerWindow { get; init; } = 3;

    /// <summary>
    /// Per-IP ceiling for OTP endpoints (send + verify), enforced by the
    /// presentation-layer rate-limit filter. Raise only in isolated
    /// integration environments where many test logins share one IP.
    /// </summary>
    public int OtpIpRateLimitMaxAttempts { get; init; } = 5;
    public int SessionExpirationDays { get; init; } = 30;
    /// <summary>
    /// Server-side secret used to HMAC OTP codes before hashing (so a database
    /// leak alone cannot brute-force 6-digit codes offline). Set via
    /// Auth:OtpPepper (see .env.example).
    /// </summary>
    public string OtpPepper { get; init; } = string.Empty;

    /// <summary>
    /// Fixed OTP code for integration/e2e environments (e.g. local or
    /// staging runs where no real SMS can be delivered). When set, SendOtp
    /// issues this code instead of a randomly generated one; it still goes
    /// through the normal hashed-storage, expiry and rate-limit paths.
    /// Leave empty (default) in every real environment so codes are random.
    /// Must be exactly 6 digits (see <see cref="Domain.Security.ValueObjects.OtpCode"/>).
    /// Set via Auth:TestOtpCode (see .env.example).
    /// </summary>
    public string TestOtpCode { get; init; } = string.Empty;

    public int LockoutDurationMinutes { get; init; } = 15;
    public int MaxFailedLoginAttempts { get; init; } = 5;
}