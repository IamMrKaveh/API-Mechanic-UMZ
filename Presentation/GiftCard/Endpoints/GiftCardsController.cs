using Application.GiftCard.Features.Commands.RedeemGiftCard;
using Application.GiftCard.Features.Shared;

namespace Presentation.GiftCard.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/gift-cards")]
[Authorize]
public sealed class GiftCardsController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpPost("redeem")]
    [ProducesResponseType(typeof(ApiResponse<RedeemGiftCardResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Redeem([FromBody] RedeemGiftCardRequest request, CancellationToken ct)
        => await Send(new RedeemGiftCardCommand(request.Code), ct);
}

public sealed record RedeemGiftCardRequest(string Code);
