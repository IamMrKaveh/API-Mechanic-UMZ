using Application.Common.Behaviors;

namespace Tests.Application.Common.Behaviors;

public class PaginationBehaviorTests
{
    private sealed record PagedRequest(int Page, int PageSize);

    private sealed record UnpagedRequest(string Query);

    private sealed record StringPagedRequest(string Page, int PageSize);

    private static PaginationBehavior<TRequest, string> Create<TRequest>() where TRequest : notnull =>
        new();

    private static Task<string> Next(CancellationToken _) => Task.FromResult("ok");

    [Theory]
    [InlineData(1, 10)]
    [InlineData(1, 1)]
    [InlineData(5, 100)]
    public async Task Handle_WithValidPagination_CallsNext(int page, int pageSize)
    {
        var behavior = Create<PagedRequest>();

        var result = await behavior.Handle(new PagedRequest(page, pageSize), Next, CancellationToken.None);

        result.ShouldBe("ok");
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(-1, 10)]
    public async Task Handle_WithPageBelowOne_ThrowsValidationOnPage(int page, int pageSize)
    {
        var behavior = Create<PagedRequest>();

        var ex = await Should.ThrowAsync<global::FluentValidation.ValidationException>(
            () => behavior.Handle(new PagedRequest(page, pageSize), Next, CancellationToken.None));

        ex.Errors.ShouldContain(e => e.PropertyName == "Page");
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, -5)]
    [InlineData(1, 101)]
    public async Task Handle_WithPageSizeOutOfRange_ThrowsValidationOnPageSize(int page, int pageSize)
    {
        var behavior = Create<PagedRequest>();

        var ex = await Should.ThrowAsync<global::FluentValidation.ValidationException>(
            () => behavior.Handle(new PagedRequest(page, pageSize), Next, CancellationToken.None));

        ex.Errors.ShouldContain(e => e.PropertyName == "PageSize");
    }

    [Fact]
    public async Task Handle_WithUnpagedRequest_CallsNextWithoutValidation()
    {
        var behavior = Create<UnpagedRequest>();

        var result = await behavior.Handle(new UnpagedRequest("anything"), Next, CancellationToken.None);

        result.ShouldBe("ok");
    }

    [Fact]
    public async Task Handle_WithNonIntegerPageProperty_CallsNextWithoutValidation()
    {
        var behavior = Create<StringPagedRequest>();

        var result = await behavior.Handle(new StringPagedRequest("not-a-number", 0), Next, CancellationToken.None);

        result.ShouldBe("ok");
    }
}
