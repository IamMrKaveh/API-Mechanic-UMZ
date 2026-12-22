using Application.Referral.Features.Queries.GetMyReferral;
using Application.Referral.Features.Shared;

namespace Presentation.Referral.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/referral")]
[Authorize]
public sealed class ReferralController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet("me")]
    [ProducesResponseType(typeof(ApiResponse<MyReferralDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyReferral(CancellationToken ct)
        => await Send(new GetMyReferralQuery(), ct);
}
