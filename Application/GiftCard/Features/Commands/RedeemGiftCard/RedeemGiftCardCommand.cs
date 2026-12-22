using Application.GiftCard.Features.Shared;

namespace Application.GiftCard.Features.Commands.RedeemGiftCard;

public sealed record RedeemGiftCardCommand(string Code) : ICommand<RedeemGiftCardResultDto>;
