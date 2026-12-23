using Domain.Tax.Aggregates;
using Domain.Tax.ValueObjects;
using Infrastructure.Persistence.Context;
using Infrastructure.Tax.Repositories;

namespace Tests.Integration.Persistence;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public sealed class InvoiceSequenceConcurrencyTests(PostgresContainerFixture fixture) : IAsyncLifetime
{
    private DBContext _context = null!;

    public Task InitializeAsync()
    {
        Skip.IfNot(fixture.IsDockerAvailable, fixture.UnavailabilityReason ?? "Docker engine not available.");
        _context = fixture.CreateContext();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (!fixture.IsDockerAvailable)
            return;

        await _context.DisposeAsync();
        await fixture.ResetAsync();
    }

    [SkippableFact]
    public async Task AllocateNextNumberAsync_ParallelIssuersProduceAGaplessSeries()
    {
        const int issuers = 20;
        var sellerKey = "platform";
        var fiscalYear = 2026;

        var ready = 0;
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<long> AllocateAsync()
        {
            await using var context = fixture.CreateContext();
            var repository = new InvoiceRepository(context);

            if (Interlocked.Increment(ref ready) == issuers)
                start.SetResult();

            await start.Task;

            await using var transaction = await context.Database.BeginTransactionAsync();
            var number = await repository.AllocateNextNumberAsync(sellerKey, fiscalYear, CancellationToken.None);
            await transaction.CommitAsync();

            return number;
        }

        var numbers = await Task.WhenAll(Enumerable.Range(0, issuers).Select(_ => AllocateAsync()));

        numbers.Distinct().Count().ShouldBe(issuers);
        numbers.OrderBy(n => n).ShouldBe(Enumerable.Range(1, issuers).Select(i => (long)i));

        await using var verify = fixture.CreateContext();
        var sequence = await verify.InvoiceSequences
            .SingleAsync(s => s.SellerKey == sellerKey && s.FiscalYear == fiscalYear);
        sequence.LastNumber.ShouldBe(issuers);
    }

    [SkippableFact]
    public async Task AllocateNextNumberAsync_ARolledBackIssuerDoesNotConsumeANumber()
    {
        const string sellerKey = "platform";
        const int fiscalYear = 2026;

        await using (var first = fixture.CreateContext())
        {
            var repository = new InvoiceRepository(first);
            await using var transaction = await first.Database.BeginTransactionAsync();
            await repository.AllocateNextNumberAsync(sellerKey, fiscalYear, CancellationToken.None);
            await transaction.RollbackAsync();
        }

        await using var second = fixture.CreateContext();
        var next = await new InvoiceRepository(second)
            .AllocateNextNumberAsync(sellerKey, fiscalYear, CancellationToken.None);

        next.ShouldBe(1L);
    }

    [SkippableFact]
    public async Task AddAsync_TheSeriesUniqueIndexRejectsADuplicateNumber()
    {
        const string sellerKey = "platform";
        const int fiscalYear = 2026;

        await using var context = fixture.CreateContext();
        var repository = new InvoiceRepository(context);

        var seller = new InvoiceSellerSnapshot("فروشنده", "10103948211", null, "نشانی", "1", "1");
        var buyer = new InvoiceBuyerSnapshot(Guid.NewGuid(), "خریدار", "09123456789", "نشانی", "1");
        var line = new InvoiceLineInput(null, "کالا", "SKU", 1, 100m, 100m, 0m, 100m, 0m, 0m, 100m, null);

        await repository.AddAsync(Invoice.Issue(
            InvoiceId.NewId(), sellerKey, fiscalYear, 1, Guid.NewGuid(), seller, buyer, [line], 0m, 0m, "IRT", DateTime.UtcNow),
            CancellationToken.None);
        await context.SaveChangesAsync();

        await repository.AddAsync(Invoice.Issue(
            InvoiceId.NewId(), sellerKey, fiscalYear, 1, Guid.NewGuid(), seller, buyer, [line], 0m, 0m, "IRT", DateTime.UtcNow),
            CancellationToken.None);

        await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }
}
