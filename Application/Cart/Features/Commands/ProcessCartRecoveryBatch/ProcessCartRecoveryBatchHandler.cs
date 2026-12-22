using System.Security.Cryptography;
using System.Text;
using Application.Cart.Features.Queries.GetEligibleCartsForRecovery;
using Application.Cart.Features.Shared;
using Application.Cart.Options;
using Application.Cart.Services;
using Application.Communication.Contracts;
using Application.Discount.Contracts;
using Application.Notification.Contracts;
using Domain.Cart.Aggregates;
using Domain.Cart.Interfaces;
using Domain.Cart.ValueObjects;
using Domain.Discount.Aggregates;
using Domain.Discount.Enums;
using Domain.Discount.Interfaces;
using Domain.Discount.ValueObjects;
using Domain.Notification.ValueObjects;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Cart.Features.Commands.ProcessCartRecoveryBatch;

public sealed class ProcessCartRecoveryBatchHandler(
    ISender sender,
    ICartRepository cartRepository,
    ICartRecoveryJourneyRepository journeyRepository,
    IUserRepository userRepository,
    IDiscountRepository discountRepository,
    INotificationService notificationService,
    IEmailService emailService,
    ISmsService smsService,
    IIdempotencyService idempotencyService,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IFeatureManager featureManager,
    IOptions<CartRecoveryOptions> options)
    : ICommandHandler<ProcessCartRecoveryBatchCommand, CartRecoveryBatchResultDto>
{
    private readonly CartRecoveryOptions _options = options.Value;

    public async Task<ServiceResult<CartRecoveryBatchResultDto>> Handle(
        ProcessCartRecoveryBatchCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AbandonedCartRecovery))
            return ServiceResult<CartRecoveryBatchResultDto>.Success(new CartRecoveryBatchResultDto());

        var batchSize = request.BatchSize is > 0
            ? Math.Min(request.BatchSize.Value, _options.BatchSize)
            : _options.BatchSize;

        var queryResult = await sender.Send(
            new GetEligibleCartsForRecoveryQuery(1, batchSize), ct);

        if (queryResult.IsFailure)
            return ServiceResult<CartRecoveryBatchResultDto>.Failure(queryResult.Error);

        var candidates = queryResult.Value.Items;
        var now = dateTimeProvider.UtcNow;
        var notifications = 0;
        var smsSent = 0;
        var smsSkipped = 0;
        var discounts = 0;
        var cancelled = 0;
        var skipped = 0;

        foreach (var candidate in candidates)
        {
            if (ct.IsCancellationRequested)
                break;

            var cartId = CartId.From(candidate.CartId);
            var userId = UserId.From(candidate.UserId);
            var cart = await cartRepository.FindByIdAsync(cartId, ct);
            var user = await userRepository.GetByIdAsync(userId, ct);
            var journey = await journeyRepository.GetActiveByCartIdAsync(cartId, ct);

            if (cart is null || user is null || !user.IsActive || cart.IsCheckedOut || cart.IsEmpty)
            {
                if (journey is not null)
                {
                    journey.Cancel(now);
                    journeyRepository.Update(journey);
                    await unitOfWork.SaveChangesAsync(ct);
                    cancelled++;
                }

                continue;
            }

            if (journey is null)
            {
                if (await journeyRepository.HasJourneySinceAsync(
                        userId, now.AddDays(-_options.WeeklyCapDays), ct))
                {
                    skipped++;
                    continue;
                }

                journey = CartRecoveryJourney.Create(cartId, userId, now);
                await journeyRepository.AddAsync(journey, ct);
                await unitOfWork.SaveChangesAsync(ct);
            }

            var action = CartRecoveryDecisionService.DecideNextAction(journey, cart, now, _options);
            switch (action)
            {
                case CartRecoveryAction.Cancel:
                    journey.Cancel(now);
                    journeyRepository.Update(journey);
                    await unitOfWork.SaveChangesAsync(ct);
                    cancelled++;
                    break;

                case CartRecoveryAction.SendNotification:
                    if (!journey.MarkNotified(now))
                        break;

                    journeyRepository.Update(journey);
                    await unitOfWork.SaveChangesAsync(ct);

                    var notificationKey = StageKey(journey.Id, "notification");
                    if (await idempotencyService.HasBeenProcessedAsync(notificationKey, ct))
                        break;

                    await notificationService.CreateNotificationAsync(
                        userId,
                        "سبد خرید شما منتظر شماست",
                        "اقلام سبد خرید شما هنوز در لِدکا منتظر تکمیل خرید هستند.",
                        NotificationType.CartRecovery.Value,
                        "/cart",
                        journey.Id.Value,
                        nameof(CartRecoveryJourney),
                        ct);

                    if (await notificationService.IsChannelEnabledAsync(
                            userId, NotificationChannel.Email, ct)
                        && !user.Email.Value.EndsWith("@temp.local", StringComparison.OrdinalIgnoreCase))
                    {
                        await emailService.SendEmailAsync(
                            user.Email.Value,
                            "سبد خرید شما در لِدکا منتظر شماست",
                            "اقلام سبد خرید شما هنوز در لِدکا منتظر تکمیل خرید هستند. برای ادامه به /cart مراجعه کنید.",
                            ct);
                    }

                    await idempotencyService.MarkAsProcessedAsync(notificationKey, "sent", ct);
                    notifications++;
                    break;

                case CartRecoveryAction.SendSms:
                    var smsAllowed = user.PhoneNumber is not null
                        && await notificationService.IsChannelEnabledAsync(
                            userId, NotificationChannel.Sms, ct);

                    if (!smsAllowed)
                    {
                        if (journey.SkipSms(now))
                        {
                            journeyRepository.Update(journey);
                            await unitOfWork.SaveChangesAsync(ct);
                            smsSkipped++;
                        }

                        break;
                    }

                    if (!journey.MarkSmsSent(now))
                        break;

                    journeyRepository.Update(journey);
                    await unitOfWork.SaveChangesAsync(ct);

                    var smsKey = StageKey(journey.Id, "sms");
                    if (await idempotencyService.HasBeenProcessedAsync(smsKey, ct))
                        break;

                    await smsService.SendSmsAsync(
                        user.PhoneNumber!,
                        "سبد خرید شما در لِدکا منتظر شماست. برای تکمیل خرید به بخش سبد خرید مراجعه کنید.",
                        ct);

                    await idempotencyService.MarkAsProcessedAsync(smsKey, "sent", ct);
                    smsSent++;
                    break;

                case CartRecoveryAction.IssueDiscount:
                    var discount = await CreateDiscountAsync(journey, now, ct);
                    if (discount is null)
                    {
                        skipped++;
                        break;
                    }

                    await discountRepository.AddAsync(discount, ct);
                    journey.MarkDiscountIssued(discount.Id, now);
                    journey.Complete(now);
                    journeyRepository.Update(journey);
                    await unitOfWork.SaveChangesAsync(ct);

                    var discountKey = StageKey(journey.Id, "discount");
                    if (await idempotencyService.HasBeenProcessedAsync(discountKey, ct))
                        break;

                    var message = $"کد تخفیف اختصاصی سبد خرید شما: {discount.Code} (اعتبار {_options.DiscountValidityHours} ساعت)";
                    await notificationService.CreateNotificationAsync(
                        userId,
                        "کد تخفیف سبد خرید شما",
                        message,
                        NotificationType.DiscountCode.Value,
                        "/cart",
                        journey.Id.Value,
                        nameof(CartRecoveryJourney),
                        ct);

                    if (await notificationService.IsChannelEnabledAsync(
                            userId, NotificationChannel.Email, ct)
                        && !user.Email.Value.EndsWith("@temp.local", StringComparison.OrdinalIgnoreCase))
                    {
                        await emailService.SendEmailAsync(
                            user.Email.Value,
                            "کد تخفیف سبد خرید شما",
                            $"{message}{Environment.NewLine}برای استفاده به /cart مراجعه کنید.",
                            ct);
                    }

                    await idempotencyService.MarkAsProcessedAsync(discountKey, "sent", ct);
                    discounts++;
                    break;
            }
        }

        return ServiceResult<CartRecoveryBatchResultDto>.Success(new CartRecoveryBatchResultDto
        {
            Candidates = candidates.Count,
            NotificationsSent = notifications,
            SmsSent = smsSent,
            SmsSkipped = smsSkipped,
            DiscountsIssued = discounts,
            Cancelled = cancelled,
            Skipped = skipped
        });
    }

    private async Task<DiscountCode?> CreateDiscountAsync(
        CartRecoveryJourney journey,
        DateTime now,
        CancellationToken ct)
    {
        var baseCode = $"CR{journey.Id.Value:N}"[..12].ToUpperInvariant();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var code = attempt == 0 ? baseCode : $"{baseCode}{attempt}";
            if (await discountRepository.GetByCodeAsync(code, ct) is not null)
                continue;

            var discount = DiscountCode.Create(
                DiscountCodeId.NewId(),
                code,
                DiscountValue.Percentage(_options.DiscountPercent),
                now,
                Money.Create(_options.MaximumDiscountAmount),
                usageLimit: 1,
                startsAt: now,
                expiresAt: now.AddHours(_options.DiscountValidityHours));

            discount.AddRestriction(
                DiscountRestrictionType.SpecificUser,
                journey.UserId.Value.ToString(),
                now);
            discount.AddRestriction(
                DiscountRestrictionType.MaximumUsagePerUser,
                "1",
                now);

            return discount;
        }

        return null;
    }

    private static Guid StageKey(CartRecoveryJourneyId journeyId, string stage)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{journeyId.Value:N}:{stage}"));
        return new Guid(hash.AsSpan(0, 16));
    }
}
