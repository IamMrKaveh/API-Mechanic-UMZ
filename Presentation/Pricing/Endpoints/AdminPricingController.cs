using Application.Pricing.Features.Commands.AcceptPriceSuggestion;
using Application.Pricing.Features.Commands.RefreshPriceSuggestions;
using Application.Pricing.Features.Commands.RejectPriceSuggestion;
using Application.Pricing.Features.Queries.GetPriceSuggestions;
using Application.Pricing.Features.Shared;

namespace Presentation.Pricing.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/admin/pricing")]
[Authorize(Roles = "Admin")]
[Tags("Admin - Dynamic pricing")]
public sealed class AdminPricingController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet("suggestions")]
    [SwaggerOperation(OperationId = "AdminPricing_ListSuggestions")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<PriceSuggestionDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSuggestions(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetPriceSuggestionsQuery(), ct));

    [HttpPost("suggestions/refresh")]
    [SwaggerOperation(OperationId = "AdminPricing_RefreshSuggestions")]
    [ProducesResponseType(typeof(ApiResponse<int>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new RefreshPriceSuggestionsCommand(), ct));

    [HttpPost("suggestions/{id:guid}/accept")]
    [SwaggerOperation(OperationId = "AdminPricing_AcceptSuggestion")]
    [ProducesResponseType(typeof(ApiResponse<PriceSuggestionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Accept(Guid id, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new AcceptPriceSuggestionCommand(id), ct));

    [HttpPost("suggestions/{id:guid}/reject")]
    [SwaggerOperation(OperationId = "AdminPricing_RejectSuggestion")]
    [ProducesResponseType(typeof(ApiResponse<PriceSuggestionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reject(
        Guid id,
        [FromBody] RejectPriceSuggestionRequest request,
        CancellationToken ct)
        => ToActionResult(await Mediator.Send(new RejectPriceSuggestionCommand(id, request.Reason), ct));
}

public sealed record RejectPriceSuggestionRequest(string Reason);
