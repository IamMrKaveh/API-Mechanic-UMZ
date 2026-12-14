using Infrastructure.Analytics.QueryServices;
using Infrastructure.Persistence.Context;

namespace Tests.Integration.Analytics;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public class GetCategoryPerformanceIntegrationTests(PostgresContainerFixture fixture) : IAsyncLifetime
{
    private readonly PostgresContainerFixture _fixture = fixture; private DBContext _context = null!; private AnalyticsQueryService _sut = null!;

    public Task InitializeAsync()
    {
        Skip.IfNot(_fixture.IsDockerAvailable, _fixture.UnavailabilityReason ?? "Docker engine not available.");

        _context = _fixture.CreateContext();
        _sut = new AnalyticsQueryService(_context);

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (!_fixture.IsDockerAvailable)
            return;

        await _context.DisposeAsync();
        await _fixture.ResetAsync();
    }

    [SkippableFact]
    public async Task GetCategoryPerformanceAsync_EmptyDatabase_ReturnsEmptyPaginatedResult()
    {
        var from = TestClock.UtcNow.AddDays(-30);
        var to = TestClock.UtcNow;

        var result = await _sut.GetCategoryPerformanceAsync(from, to, 1, 10, CancellationToken.None);

        result.ShouldNotBeNull();
        result.Items.ShouldNotBeNull();
        result.Items.ShouldBeEmpty();
        result.TotalCount.ShouldBe(0);
        result.Page.ShouldBe(1);
    }

    [SkippableFact]
    public async Task GetCategoryPerformanceAsync_NullDateRangeOnEmptyDatabase_ReturnsEmptyPaginatedResult()
    {
        var result = await _sut.GetCategoryPerformanceAsync(null, null, 1, 10, CancellationToken.None);

        result.ShouldNotBeNull();
        result.Items.ShouldBeEmpty();
        result.TotalCount.ShouldBe(0);
    }
}
