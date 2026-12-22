using Application.Campaign.Features.Queries.GetActiveCampaigns;
using Application.Campaign.Features.Shared;

namespace Presentation.Campaign.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/campaigns")]
[AllowAnonymous]
public sealed class CampaignsController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet("active")]
    [SwaggerOperation(OperationId = "Campaigns_GetActive")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<CampaignDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetActive(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetActiveCampaignsQuery(), ct));
}
