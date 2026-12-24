using Application.Loyalty.Features.Commands.AdjustLoyaltyPoints;
using Application.Loyalty.Features.Commands.UpsertLoyaltyTier;
using Application.Loyalty.Features.Queries.GetLoyaltyTiers;
using Application.Loyalty.Features.Shared;

namespace Presentation.Loyalty.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/admin/loyalty")]
[Authorize(Roles = "Admin")]
[Tags("Admin - Loyalty")]
public sealed class AdminLoyaltyController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet("tiers")]
    [SwaggerOperation(OperationId = "AdminLoyalty_ListTiers")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<LoyaltyTierDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTiers(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetLoyaltyTiersQuery(), ct));

    [HttpPost("tiers")]
    [SwaggerOperation(OperationId = "AdminLoyalty_CreateTier")]
    [ProducesResponseType(typeof(ApiResponse<LoyaltyTierDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateTier([FromBody] UpsertLoyaltyTierRequest request, CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new UpsertLoyaltyTierCommand(
                    null,
                    request.Name,
                    request.MinSpend,
                    request.EarnMultiplier,
                    request.FreeShipping,
                    request.EarlyCampaignAccessHours),
                ct),
            StatusCodes.Status201Created);

    [HttpPut("tiers/{id:guid}")]
    [SwaggerOperation(OperationId = "AdminLoyalty_UpdateTier")]
    [ProducesResponseType(typeof(ApiResponse<LoyaltyTierDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateTier(
        Guid id,
        [FromBody] UpsertLoyaltyTierRequest request,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new UpsertLoyaltyTierCommand(
                    id,
                    request.Name,
                    request.MinSpend,
                    request.EarnMultiplier,
                    request.FreeShipping,
                    request.EarlyCampaignAccessHours),
                ct));

    [HttpPost("adjustments")]
    [SwaggerOperation(OperationId = "AdminLoyalty_AdjustPoints")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Adjust([FromBody] AdjustLoyaltyPointsRequest request, CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new AdjustLoyaltyPointsCommand(request.UserId, request.Points, request.Reason),
                ct));
}

public sealed record UpsertLoyaltyTierRequest(
    string Name,
    decimal MinSpend,
    decimal EarnMultiplier,
    bool FreeShipping,
    int EarlyCampaignAccessHours);

public sealed record AdjustLoyaltyPointsRequest(Guid UserId, int Points, string Reason);
