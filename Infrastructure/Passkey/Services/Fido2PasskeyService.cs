using Application.Passkey.Contracts;
using Application.Passkey.Features.Shared;
using Application.Passkey.Options;
using Application.Passkey.Services;
using Fido2NetLib;
using Fido2NetLib.Exceptions;
using Fido2NetLib.Objects;

namespace Infrastructure.Passkey.Services;

public sealed class Fido2PasskeyService : IPasskeyService
{
    private readonly Fido2 _fido2;
    private readonly ILogger<Fido2PasskeyService> _logger;

    public Fido2PasskeyService(IOptions<PasskeyOptions> options, ILogger<Fido2PasskeyService> logger)
    {
        _logger = logger;
        var settings = options.Value;
        _fido2 = new Fido2(new Fido2Configuration
        {
            RPID = settings.RpId,
            RPName = settings.RpName,
            Origins = new HashSet<string>(settings.AllowedOrigins, StringComparer.OrdinalIgnoreCase),
            Timeout = 60000,
            ChallengeSize = 32
        });
    }

    public PasskeyRegistrationOptionsResult CreateRegistrationOptions(
        string flowId,
        Guid userId,
        string userName,
        string displayName,
        IReadOnlyList<PasskeyCredentialDescriptorDto> excludeCredentials)
    {
        var options = _fido2.RequestNewCredential(new RequestNewCredentialParams
        {
            User = new Fido2User
            {
                Id = userId.ToByteArray(),
                Name = userName,
                DisplayName = displayName
            },
            ExcludeCredentials = excludeCredentials.Select(ToDescriptor).ToList(),
            AuthenticatorSelection = new AuthenticatorSelection
            {
                ResidentKey = ResidentKeyRequirement.Preferred,
                UserVerification = UserVerificationRequirement.Preferred
            },
            AttestationPreference = AttestationConveyancePreference.None,
            PubKeyCredParams = PubKeyCredParam.Defaults
        });

        var dto = new PasskeyRegistrationOptionsDto(
            flowId,
            PasskeyEncoding.Encode(options.Challenge),
            new PasskeyRpDto(options.Rp.Id, options.Rp.Name),
            new PasskeyUserDto(
                PasskeyEncoding.Encode(options.User.Id),
                options.User.Name,
                options.User.DisplayName),
            options.PubKeyCredParams
                .Select(p => new PasskeyCredentialParameterDto("public-key", (int)p.Alg))
                .ToList(),
            (int)options.Timeout,
            "none",
            options.ExcludeCredentials.Select(ToDto).ToList(),
            new PasskeyAuthenticatorSelectionDto(null, "preferred", "preferred"));

        return new PasskeyRegistrationOptionsResult(dto, options.ToJson());
    }

    public async Task<PasskeyRegistrationVerificationResult> VerifyRegistrationAsync(
        string optionsJson,
        PasskeyRegistrationResponseDto response,
        Func<string, Task<bool>> isCredentialIdUnique,
        CancellationToken ct = default)
    {
        try
        {
            var original = CredentialCreateOptions.FromJson(optionsJson);
            var raw = new AuthenticatorAttestationRawResponse
            {
                Id = response.Id,
                RawId = PasskeyEncoding.Decode(response.RawId),
                Type = ParseCredentialType(response.Type),
                Response = new AuthenticatorAttestationRawResponse.AttestationResponse
                {
                    AttestationObject = PasskeyEncoding.Decode(response.AttestationObject),
                    ClientDataJson = PasskeyEncoding.Decode(response.ClientDataJson),
                    Transports = ParseTransports(response.Transports)
                },
                ClientExtensionResults = new AuthenticationExtensionsClientOutputs()
            };

            var result = await _fido2.MakeNewCredentialAsync(new MakeNewCredentialParams
            {
                AttestationResponse = raw,
                OriginalOptions = original,
                IsCredentialIdUniqueToUserCallback = async (args, _) =>
                    await isCredentialIdUnique(PasskeyEncoding.Encode(args.CredentialId))
            }, ct);

            return new PasskeyRegistrationVerificationResult(
                true,
                PasskeyEncoding.Encode(result.Id),
                result.PublicKey,
                result.SignCount,
                result.AaGuid);
        }
        catch (Exception ex) when (ex is Fido2VerificationException or FormatException or ArgumentException or InvalidOperationException)
        {
            _logger.LogWarning("Passkey registration verification failed: {Reason}", ex.Message);
            return new PasskeyRegistrationVerificationResult(false, string.Empty, [], 0, Guid.Empty);
        }
    }

    public PasskeyLoginOptionsResult CreateAssertionOptions(
        string flowId,
        IReadOnlyList<PasskeyCredentialDescriptorDto> allowCredentials)
    {
        var options = _fido2.GetAssertionOptions(new GetAssertionOptionsParams
        {
            AllowedCredentials = allowCredentials.Select(ToDescriptor).ToList(),
            UserVerification = UserVerificationRequirement.Preferred
        });

        var dto = new PasskeyLoginOptionsDto(
            flowId,
            PasskeyEncoding.Encode(options.Challenge),
            options.RpId ?? string.Empty,
            (int)options.Timeout,
            "preferred",
            options.AllowCredentials.Select(ToDto).ToList());

        return new PasskeyLoginOptionsResult(dto, options.ToJson());
    }

    public async Task<PasskeyAssertionVerificationResult> VerifyAssertionAsync(
        string optionsJson,
        PasskeyAssertionResponseDto response,
        byte[] storedPublicKey,
        uint storedSignCount,
        Guid expectedUserId,
        CancellationToken ct = default)
    {
        try
        {
            var original = AssertionOptions.FromJson(optionsJson);
            var raw = new AuthenticatorAssertionRawResponse
            {
                Id = response.Id,
                RawId = PasskeyEncoding.Decode(response.RawId),
                Type = ParseCredentialType(response.Type),
                Response = new AuthenticatorAssertionRawResponse.AssertionResponse
                {
                    AuthenticatorData = PasskeyEncoding.Decode(response.AuthenticatorData),
                    Signature = PasskeyEncoding.Decode(response.Signature),
                    ClientDataJson = PasskeyEncoding.Decode(response.ClientDataJson),
                    UserHandle = string.IsNullOrWhiteSpace(response.UserHandle)
                        ? null
                        : PasskeyEncoding.Decode(response.UserHandle)
                },
                ClientExtensionResults = new AuthenticationExtensionsClientOutputs()
            };

            var expectedUserHandle = expectedUserId.ToByteArray();
            var result = await _fido2.MakeAssertionAsync(new MakeAssertionParams
            {
                AssertionResponse = raw,
                OriginalOptions = original,
                StoredPublicKey = storedPublicKey,
                StoredSignatureCounter = storedSignCount,
                IsUserHandleOwnerOfCredentialIdCallback = (args, _) =>
                    Task.FromResult(args.UserHandle is not null
                        && args.UserHandle.AsSpan().SequenceEqual(expectedUserHandle))
            }, ct);

            return new PasskeyAssertionVerificationResult(true, result.SignCount, false);
        }
        catch (Fido2VerificationException ex) when (ex.Code == Fido2ErrorCode.InvalidSignCount)
        {
            _logger.LogWarning("Passkey assertion rejected because the signature counter decreased.");
            return new PasskeyAssertionVerificationResult(false, 0, true);
        }
        catch (Exception ex) when (ex is Fido2VerificationException or FormatException or ArgumentException or InvalidOperationException)
        {
            _logger.LogWarning("Passkey assertion verification failed: {Reason}", ex.Message);
            return new PasskeyAssertionVerificationResult(false, 0, false);
        }
    }

    private static PublicKeyCredentialDescriptor ToDescriptor(PasskeyCredentialDescriptorDto dto)
    {
        var transports = ParseTransports(dto.Transports);

        return new PublicKeyCredentialDescriptor(
            PublicKeyCredentialType.PublicKey,
            PasskeyEncoding.Decode(dto.Id),
            transports.Length == 0 ? null : transports);
    }

    private static PasskeyCredentialDescriptorDto ToDto(PublicKeyCredentialDescriptor descriptor)
    {
        var transports = descriptor.Transports?
            .Select(ToTransportName)
            .ToList();

        return new PasskeyCredentialDescriptorDto(
            "public-key",
            PasskeyEncoding.Encode(descriptor.Id),
            transports is { Count: > 0 } ? transports : null);
    }

    private static PublicKeyCredentialType? ParseCredentialType(string? type)
        => string.Equals(type, "public-key", StringComparison.Ordinal)
            ? PublicKeyCredentialType.PublicKey
            : null;

    private static AuthenticatorTransport[] ParseTransports(IReadOnlyList<string>? transports)
    {
        if (transports is null || transports.Count == 0)
            return [];

        var parsed = new List<AuthenticatorTransport>();
        foreach (var transport in transports)
        {
            var value = ParseTransport(transport);
            if (value.HasValue)
                parsed.Add(value.Value);
        }

        return parsed.ToArray();
    }

    private static AuthenticatorTransport? ParseTransport(string? transport)
        => transport?.Trim().ToLowerInvariant() switch
        {
            "usb" => AuthenticatorTransport.Usb,
            "nfc" => AuthenticatorTransport.Nfc,
            "ble" => AuthenticatorTransport.Ble,
            "smart-card" => AuthenticatorTransport.SmartCard,
            "hybrid" => AuthenticatorTransport.Hybrid,
            "internal" => AuthenticatorTransport.Internal,
            _ => null
        };

    private static string ToTransportName(AuthenticatorTransport transport)
        => transport switch
        {
            AuthenticatorTransport.Usb => "usb",
            AuthenticatorTransport.Nfc => "nfc",
            AuthenticatorTransport.Ble => "ble",
            AuthenticatorTransport.SmartCard => "smart-card",
            AuthenticatorTransport.Hybrid => "hybrid",
            AuthenticatorTransport.Internal => "internal",
            _ => "internal"
        };
}
