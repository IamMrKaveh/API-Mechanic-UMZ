using Application.Passkey.Features.Shared;

namespace Presentation.Auth.Requests;

public sealed record PasskeyRegistrationCompleteRequest(
    string FlowId,
    string? Name,
    PasskeyRegistrationResponseDto Response);

public sealed record PasskeyLoginCompleteRequest(
    string FlowId,
    PasskeyAssertionResponseDto Response);
