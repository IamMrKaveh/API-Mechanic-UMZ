using Application.Common.Interfaces;
using Application.Order.Contracts;
using Application.Order.Features.Queries.GetAdminOrders;
using Application.Order.Features.Shared;
using Domain.User.ValueObjects;
using SharedKernel.Models;
using Tests.TestInfrastructure.Assertions;

namespace Tests.Application.Order.Features.Queries.GetAdminOrders;

public class GetAdminOrdersHandlerTests : HandlerTestBase
{
    private readonly IOrderQueryService _orderQueryService = Substitute.For<IOrderQueryService>(); private readonly GetAdminOrdersHandler _sut;

    public GetAdminOrdersHandlerTests()
    {
        _sut = new GetAdminOrdersHandler(_orderQueryService);
    }

    [Fact]
    public async Task Handle_ForwardsFiltersAndRequestedUserIdToQueryServiceAndReturnsResult()
    {
        var expected = new PaginatedResult<AdminOrderDto> { Items = new List<AdminOrderDto> { new() }, TotalCount = 1, Page = 1, PageSize = 20 };
        UserId? capturedUser = null;
        string? capturedStatus = null;
        _orderQueryService
            .GetAdminOrdersAsync(
                Arg.Do<UserId?>(u => capturedUser = u),
                Arg.Do<string?>(s => capturedStatus = s),
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<bool?>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(expected);

        var requestedUserId = Guid.NewGuid();
        var query = new GetAdminOrdersQuery(requestedUserId, "Paid", new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), true, 1, 20);

        var result = await _sut.Handle(query, CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.ShouldBe(expected);
        capturedUser.ShouldBe(UserId.From(requestedUserId));
        capturedStatus.ShouldBe("Paid");
    }

    [Fact]
    public async Task Handle_WithNoRequestedUserId_ForwardsNullUserFilter()
    {
        UserId? capturedUser = UserId.From(Guid.NewGuid());
        _orderQueryService
            .GetAdminOrdersAsync(
                Arg.Do<UserId?>(u => capturedUser = u),
                Arg.Any<string?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<bool?>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(new PaginatedResult<AdminOrderDto> { Items = [], TotalCount = 0, Page = 1, PageSize = 10 });

        var query = new GetAdminOrdersQuery(null, null, null, null, null, 1, 10);

        await _sut.Handle(query, CancellationToken.None);

        capturedUser.ShouldBeNull();
    }
}
