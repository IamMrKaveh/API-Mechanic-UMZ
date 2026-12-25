using Domain.Assistant.Aggregates;
using Domain.Assistant.Enums;
using Domain.Assistant.Interfaces;
using Domain.Assistant.ValueObjects;
using Domain.User.ValueObjects;
using Infrastructure.Assistant.Repositories;
using Infrastructure.Persistence.Context;

namespace Tests.Integration.Persistence;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public sealed class AssistantPersistenceTests(PostgresContainerFixture fixture) : IAsyncLifetime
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
    public async Task ConversationRepository_PersistsMessagesAndPurgesExpiredConversations()
    {
        var now = DateTime.UtcNow;
        var expired = Conversation.Start(UserId.NewId(), now.AddDays(-120));
        expired.AddMessage(ConversationRole.User, "پیام قدیمی", null, 3, false, now.AddDays(-120));
        expired.AddMessage(ConversationRole.Assistant, "پاسخ قدیمی", null, 4, false, now.AddDays(-120));
        var fresh = Conversation.Start(UserId.NewId(), now);
        fresh.AddMessage(ConversationRole.User, "پیام جدید", null, 2, false, now);

        await using (var seed = fixture.CreateContext())
        {
            var repository = new ConversationRepository(seed);
            await repository.AddAsync(expired, CancellationToken.None);
            await repository.AddAsync(fresh, CancellationToken.None);
            await seed.SaveChangesAsync();
        }

        await using (var verify = fixture.CreateContext())
        {
            var repository = new ConversationRepository(verify);
            var loaded = await repository.GetByIdWithMessagesAsync(expired.Id, CancellationToken.None);
            loaded.ShouldNotBeNull();
            loaded!.Messages.Count.ShouldBe(2);

            var cutoff = now.AddDays(-90);
            var expiredList = await repository.ListExpiredAsync(cutoff, 10, CancellationToken.None);
            expiredList.Select(c => c.Id).ShouldContain(expired.Id);
            expiredList.Select(c => c.Id).ShouldNotContain(fresh.Id);

            repository.RemoveConversations(expiredList);
            await verify.SaveChangesAsync();
        }

        await using var final = fixture.CreateContext();
        (await final.Conversations.CountAsync()).ShouldBe(1);
        (await final.ConversationMessages.CountAsync()).ShouldBe(1);
    }

    [SkippableFact]
    public async Task KnowledgeArticleRepository_SearchesOnlyPublishedArticles()
    {
        var now = DateTime.UtcNow;
        await using (var seed = fixture.CreateContext())
        {
            seed.KnowledgeArticles.Add(KnowledgeArticle.Create(
                "سیاست ارسال ویژه", "Policy", "ارسال سریع برای مشتریان", true, now));
            seed.KnowledgeArticles.Add(KnowledgeArticle.Create(
                "پیش‌نویس داخلی", "FAQ", "ارسال سریع محرمانه", false, now));
            await seed.SaveChangesAsync();
        }

        await using var verify = fixture.CreateContext();
        var repository = new KnowledgeArticleRepository(verify);
        var results = await repository.SearchPublishedAsync("ارسال", 10, CancellationToken.None);

        results.Count.ShouldBe(1);
        results[0].Title.ShouldBe("سیاست ارسال ویژه");
    }
}
