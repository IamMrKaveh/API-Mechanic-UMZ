using Application.Auth.Features.Shared;
using Application.Passkey.Features.Commands.BeginPasskeyLogin;
using Application.Passkey.Features.Commands.BeginPasskeyRegistration;
using Application.Passkey.Features.Commands.CompletePasskeyLogin;
using Application.Passkey.Features.Commands.CompletePasskeyRegistration;
using Application.Passkey.Features.Commands.DeletePasskey;
using Application.Passkey.Features.Queries.ListPasskeys;
using Application.Passkey.Features.Shared;
using Presentation.Auth.Requests;
using Presentation.Common.Cookies;

namespace Presentation.Auth.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/auth/admin/passkeys")]
[Authorize(Roles = "Admin")]
public sealed class AdminPasskeysController(
    IMediator mediator,
    IAuthCookieService cookieService) : BaseApiController(mediator)
{
    [HttpPost("login/begin")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<PasskeyLoginOptionsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> LoginBegin(CancellationToken ct)
        => await Send(new BeginPasskeyLoginCommand(), ct);

    [HttpPost("login/complete")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<AuthResultResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> LoginComplete(
        [FromBody] PasskeyLoginCompleteRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(
            new CompletePasskeyLoginCommand(request.FlowId, request.Response), ct);

        if (!result.IsSuccess)
            return ToActionResult(result);

        var auth = result.Value;
        cookieService.WriteRefreshToken(Response, auth.RefreshToken, auth.RefreshTokenExpiresAt);

        return Ok(new ApiResponse<AuthResultResponse>(AuthResultResponse.FromAuthResult(auth), true, null));
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<PasskeyCredentialDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct)
        => await Send(new ListPasskeysQuery(), ct);

    [HttpPost("register/begin")]
    [ProducesResponseType(typeof(ApiResponse<PasskeyRegistrationOptionsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RegisterBegin(CancellationToken ct)
        => await Send(new BeginPasskeyRegistrationCommand(), ct);

    [HttpPost("register/complete")]
    [ProducesResponseType(typeof(ApiResponse<PasskeyCredentialDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RegisterComplete(
        [FromBody] PasskeyRegistrationCompleteRequest request,
        CancellationToken ct)
        => await Send(
            new CompletePasskeyRegistrationCommand(request.FlowId, request.Name, request.Response), ct);

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
        => await Send(new DeletePasskeyCommand(id), ct);
}
