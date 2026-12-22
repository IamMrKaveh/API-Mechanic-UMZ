using Application.Passkey.Features.Shared;

namespace Application.Passkey.Contracts;

public interface IPasskeyService
{
    PasskeyRegistrationOptionsResult CreateRegistrationOptions(
        string flowId,
        Guid userId,
        string userName,
        string displayName,
        IReadOnlyList<PasskeyCredentialDescriptorDto> excludeCredentials);

    Task<PasskeyRegistrationVerificationResult> VerifyRegistrationAsync(
        string optionsJson,
        PasskeyRegistrationResponseDto response,
        Func<string, Task<bool>> isCredentialIdUnique,
        CancellationToken ct = default);

    PasskeyLoginOptionsResult CreateAssertionOptions(
        string flowId,
        IReadOnlyList<PasskeyCredentialDescriptorDto> allowCredentials);

    Task<PasskeyAssertionVerificationResult> VerifyAssertionAsync(
        string optionsJson,
        PasskeyAssertionResponseDto response,
        byte[] storedPublicKey,
        uint storedSignCount,
        Guid expectedUserId,
        CancellationToken ct = default);
}

public sealed record PasskeyRegistrationOptionsResult(
    PasskeyRegistrationOptionsDto Options,
    string SerializedOptions);

public sealed record PasskeyLoginOptionsResult(
    PasskeyLoginOptionsDto Options,
    string SerializedOptions);

public sealed record PasskeyRegistrationVerificationResult(
    bool Success,
    string CredentialId,
    byte[] PublicKey,
    uint SignCount,
    Guid AaGuid);

public sealed record PasskeyAssertionVerificationResult(
    bool Success,
    uint SignCount,
    bool SignCountDecreased);
