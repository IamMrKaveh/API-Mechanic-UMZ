using Application.Push.Features.Commands.SubscribePush;
using Application.Push.Features.Commands.UnsubscribePush;
using Application.Push.Features.Queries.GetVapidPublicKey;
using Application.Push.Features.Shared;

namespace Presentation.Push.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/push")]
public sealed class PushController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet("vapid-public-key")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<VapidPublicKeyDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetVapidPublicKey(CancellationToken ct)
        => await Send(new GetVapidPublicKeyQuery(), ct);

    [HttpPost("subscribe")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Subscribe([FromBody] SubscribePushRequest request, CancellationToken ct)
        => await Send(new SubscribePushCommand(request.Endpoint, request.P256dh, request.Auth), ct);

    [HttpDelete("subscribe")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Unsubscribe([FromBody] UnsubscribePushRequest request, CancellationToken ct)
        => await Send(new UnsubscribePushCommand(request.Endpoint), ct);
}

public sealed record SubscribePushRequest(string Endpoint, string P256dh, string Auth);
public sealed record UnsubscribePushRequest(string Endpoint);
