using Application.Loyalty.Features.Queries.GetLoyaltyAccount;
using Application.Loyalty.Features.Queries.GetLoyaltyHistory;
using Application.Loyalty.Features.Queries.GetLoyaltyTiers;
using Application.Loyalty.Features.Shared;

namespace Presentation.Loyalty.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/loyalty")]
[Authorize]
[Tags("Loyalty")]
public sealed class LoyaltyController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet("account")]
    [SwaggerOperation(OperationId = "Loyalty_GetAccount")]
    [ProducesResponseType(typeof(ApiResponse<LoyaltyAccountDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAccount(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetLoyaltyAccountQuery(), ct));

    [HttpGet("history")]
    [SwaggerOperation(OperationId = "Loyalty_GetHistory")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<LoyaltyEntryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHistory(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
        => ToActionResult(await Mediator.Send(new GetLoyaltyHistoryQuery(page, pageSize), ct));

    [HttpGet("tiers")]
    [SwaggerOperation(OperationId = "Loyalty_ListTiers")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<LoyaltyTierDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTiers(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetLoyaltyTiersQuery(), ct));
}
