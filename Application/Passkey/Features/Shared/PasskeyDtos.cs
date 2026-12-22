namespace Application.Passkey.Features.Shared;

public sealed record PasskeyRegistrationOptionsDto(
    string FlowId,
    string Challenge,
    PasskeyRpDto Rp,
    PasskeyUserDto User,
    IReadOnlyList<PasskeyCredentialParameterDto> PubKeyCredParams,
    int Timeout,
    string Attestation,
    IReadOnlyList<PasskeyCredentialDescriptorDto> ExcludeCredentials,
    PasskeyAuthenticatorSelectionDto AuthenticatorSelection);

public sealed record PasskeyRpDto(string Id, string Name);

public sealed record PasskeyUserDto(string Id, string Name, string DisplayName);

public sealed record PasskeyCredentialParameterDto(string Type, int Alg);

public sealed record PasskeyCredentialDescriptorDto(
    string Type,
    string Id,
    IReadOnlyList<string>? Transports = null);

public sealed record PasskeyAuthenticatorSelectionDto(
    string? AuthenticatorAttachment,
    string ResidentKey,
    string UserVerification);

public sealed record PasskeyLoginOptionsDto(
    string FlowId,
    string Challenge,
    string RpId,
    int Timeout,
    string UserVerification,
    IReadOnlyList<PasskeyCredentialDescriptorDto> AllowCredentials);

public sealed record PasskeyRegistrationResponseDto(
    string Id,
    string RawId,
    string Type,
    string ClientDataJson,
    string AttestationObject,
    IReadOnlyList<string>? Transports = null);

public sealed record PasskeyAssertionResponseDto(
    string Id,
    string RawId,
    string Type,
    string ClientDataJson,
    string AuthenticatorData,
    string Signature,
    string? UserHandle = null);

public sealed record PasskeyCredentialDto(
    Guid Id,
    string Name,
    Guid AaGuid,
    DateTime CreatedAt,
    DateTime? LastUsedAt,
    uint SignCount);
