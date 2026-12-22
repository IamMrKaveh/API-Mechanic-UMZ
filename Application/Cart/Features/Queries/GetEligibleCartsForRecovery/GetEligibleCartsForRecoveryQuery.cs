using Application.Cart.Features.Shared;
using Application.Cart.Options;
using Domain.Cart.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.Extensions.Options;
using SharedKernel.Abstractions.Interfaces;
using SharedKernel.Models;

namespace Application.Cart.Features.Queries.GetEligibleCartsForRecovery;

public sealed record GetEligibleCartsForRecoveryQuery(int Page = 1, int PageSize = 200)
    : IQuery<PaginatedResult<EligibleCartDto>>;

public sealed class GetEligibleCartsForRecoveryHandler(
    ICartRecoveryJourneyRepository journeyRepository,
    IDateTimeProvider dateTimeProvider,
    IOptions<CartRecoveryOptions> options)
    : IQueryHandler<GetEligibleCartsForRecoveryQuery, PaginatedResult<EligibleCartDto>>
{
    private readonly CartRecoveryOptions _options = options.Value;

    public async Task<ServiceResult<PaginatedResult<EligibleCartDto>>> Handle(
        GetEligibleCartsForRecoveryQuery request,
        CancellationToken ct)
    {
        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = Math.Clamp(request.PageSize, 1, _options.BatchSize);
        var now = dateTimeProvider.UtcNow;
        var activityCutoff = now.AddMinutes(-_options.NotificationDelayMinutes);
        var journeyCutoff = now.AddDays(-_options.WeeklyCapDays);

        var result = await journeyRepository.GetEligibleCartsAsync(
            activityCutoff, journeyCutoff, page, pageSize, ct);

        var items = result.Items
            .Select(c => new EligibleCartDto
            {
                CartId = c.CartId.Value,
                UserId = c.UserId.Value,
                LastActivityAt = c.LastActivityAt
            })
            .ToList();

        return ServiceResult<PaginatedResult<EligibleCartDto>>.Success(
            new PaginatedResult<EligibleCartDto>(items, result.TotalCount, page, pageSize));
    }
}
