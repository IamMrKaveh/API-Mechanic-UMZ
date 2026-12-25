using Application.Assistant.Contracts;
using Application.Assistant.Features.Commands.CreateKnowledgeArticle;
using Application.Assistant.Features.Commands.DeleteKnowledgeArticle;
using Application.Assistant.Features.Commands.ReindexAssistantKnowledge;
using Application.Assistant.Features.Commands.UpdateKnowledgeArticle;
using Application.Assistant.Features.Queries.GetKnowledgeArticles;
using Application.Assistant.Features.Queries.GetTicketReplySuggestion;
using Application.Assistant.Options;
using Domain.Assistant.Aggregates;
using Domain.Assistant.Interfaces;
using Domain.Assistant.ValueObjects;
using Domain.Support.Aggregates;
using Domain.Support.Entities;
using Domain.Support.Interfaces;
using Domain.Support.ValueObjects;
using FluentValidation.TestHelper;
using Microsoft.Extensions.Options;
using SharedContracts.FeatureManagement;
using SharedKernel.ValueObjects;

namespace Tests.Phase3.Assistant;

public class AssistantKnowledgeCommandTests : HandlerTestBase
{
    private static readonly DateTime Now = new(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc);

    private readonly IKnowledgeArticleRepository _articles = Substitute.For<IKnowledgeArticleRepository>();
    private readonly IAssistantRetriever _retriever = Substitute.For<IAssistantRetriever>();
    private readonly ITicketRepository _tickets = Substitute.For<ITicketRepository>();
    private readonly IChatModelClient _chat = Substitute.For<IChatModelClient>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();
    private readonly AssistantOptions _options = new();

    public AssistantKnowledgeCommandTests()
    {
        SetUtcNow(Now);
        _features.IsEnabledAsync(FeatureFlags.AiAssistant).Returns(true);
    }

    private CreateKnowledgeArticleHandler CreateCreate() => new(
        _articles, _retriever, UnitOfWork, _features, DateTimeProvider);

    private UpdateKnowledgeArticleHandler CreateUpdate() => new(
        _articles, _retriever, UnitOfWork, _features, DateTimeProvider);

    private DeleteKnowledgeArticleHandler CreateDelete() => new(
        _articles, _retriever, UnitOfWork, _features);

    private ReindexAssistantKnowledgeHandler CreateReindex() => new(_retriever, _features);

    private GetKnowledgeArticlesHandler CreateList() => new(_articles, _features);

    private GetTicketReplySuggestionHandler CreateSuggestion() => new(
        _tickets, _chat, _features, Options.Create(_options));

    private static KnowledgeArticle Article(bool published = true)
        => KnowledgeArticle.Create("سیاست ارسال", "Policy", "ارسال سریع", published, Now);

    private static Ticket TicketWithMessage(string content)
    {
        var ticket = new TicketBuilder().WithSubject("مشکل در پرداخت").WithCategoryValue("Billing").Build();
        ticket.AddMessage(
            TicketMessageId.NewId(),
            ticket.CustomerId,
            global::Domain.Support.Enums.TicketMessageSenderType.Customer,
            content,
            Now);
        return ticket;
    }

    [Fact]
    public async Task Create_AddsArticleAndIndexesIt()
    {
        KnowledgeArticle? added = null;
        await _articles.AddAsync(Arg.Do<KnowledgeArticle>(a => added = a), Arg.Any<CancellationToken>());

        var result = await CreateCreate().Handle(
            new CreateKnowledgeArticleCommand("  سیاست ارسال  ", "Policy", "  ارسال سریع  ", true),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.Title.ShouldBe("سیاست ارسال");
        result.Value.IsPublished.ShouldBeTrue();
        added.ShouldNotBeNull();
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _retriever.Received(1).IndexArticleAsync(added!, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_WhenFlagDisabled_ReturnsFailure()
    {
        _features.IsEnabledAsync(FeatureFlags.AiAssistant).Returns(false);

        var result = await CreateCreate().Handle(
            new CreateKnowledgeArticleCommand("عنوان", "Policy", "متن", true),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Failure);
        await _articles.DidNotReceive().AddAsync(Arg.Any<KnowledgeArticle>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_WhenMissing_ReturnsNotFound()
    {
        _articles.GetByIdAsync(Arg.Any<KnowledgeArticleId>(), Arg.Any<CancellationToken>())
            .Returns((KnowledgeArticle?)null);

        var result = await CreateUpdate().Handle(
            new UpdateKnowledgeArticleCommand(Guid.NewGuid(), "عنوان", "Policy", "متن", true),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.NotFound);
    }

    [Fact]
    public async Task Update_ChangesArticleAndReindexesIt()
    {
        var article = Article();
        _articles.GetByIdAsync(article.Id, Arg.Any<CancellationToken>()).Returns(article);

        var result = await CreateUpdate().Handle(
            new UpdateKnowledgeArticleCommand(article.Id.Value, "عنوان جدید", "FAQ", "متن جدید", false),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.Title.ShouldBe("عنوان جدید");
        result.Value.IsPublished.ShouldBeFalse();
        _articles.Received(1).Update(article);
        await _retriever.Received(1).IndexArticleAsync(article, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_RemovesArticleAndIndexEntry()
    {
        var article = Article();
        _articles.GetByIdAsync(article.Id, Arg.Any<CancellationToken>()).Returns(article);

        var result = await CreateDelete().Handle(
            new DeleteKnowledgeArticleCommand(article.Id.Value),
            CancellationToken.None);

        result.ShouldBeSuccess();
        _articles.Received(1).Remove(article);
        await _retriever.Received(1).RemoveArticleAsync(article.Id.Value, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_WhenMissing_ReturnsNotFound()
    {
        _articles.GetByIdAsync(Arg.Any<KnowledgeArticleId>(), Arg.Any<CancellationToken>())
            .Returns((KnowledgeArticle?)null);

        var result = await CreateDelete().Handle(
            new DeleteKnowledgeArticleCommand(Guid.NewGuid()),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.NotFound);
    }

    [Fact]
    public async Task Reindex_ReturnsIndexedCountAndPropagatesFailure()
    {
        _retriever.ReindexAsync(Arg.Any<CancellationToken>()).Returns(ServiceResult<int>.Success(7));

        var success = await CreateReindex().Handle(new ReindexAssistantKnowledgeCommand(), CancellationToken.None);

        success.ShouldBeSuccess();
        success.Value.IndexedCount.ShouldBe(7);

        _retriever.ReindexAsync(Arg.Any<CancellationToken>())
            .Returns(ServiceResult<int>.Failure("index down", ErrorType.BusinessRule));
        var failure = await CreateReindex().Handle(new ReindexAssistantKnowledgeCommand(), CancellationToken.None);
        failure.ShouldFailWithType(ErrorType.BusinessRule);
    }

    [Fact]
    public async Task List_ReturnsMappedArticlesAndRespectsFlag()
    {
        _articles.ListAllAsync(Arg.Any<CancellationToken>())
            .Returns(new List<KnowledgeArticle> { Article() });

        var result = await CreateList().Handle(new GetKnowledgeArticlesQuery(), CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.Count.ShouldBe(1);
        result.Value[0].Title.ShouldBe("سیاست ارسال");

        _features.IsEnabledAsync(FeatureFlags.AiAssistant).Returns(false);
        var disabled = await CreateList().Handle(new GetKnowledgeArticlesQuery(), CancellationToken.None);
        disabled.ShouldFailWith(ErrorCode.Failure);
    }

    [Fact]
    public async Task Suggestion_ParsesModelJsonWithoutChangingAnything()
    {
        var ticket = TicketWithMessage("پرداخت من ناموفق بود و فوری است");
        _tickets.GetByIdWithMessagesAsync(ticket.Id, Arg.Any<CancellationToken>()).Returns(ticket);
        _chat.CompleteAsync(Arg.Any<ChatCompletionRequest>(), Arg.Any<CancellationToken>())
            .Returns("{\"category\":\"Billing\",\"priority\":\"Urgent\",\"draftReply\":\"سلام، پرداخت شما بررسی شد.\"}");

        var result = await CreateSuggestion().Handle(
            new GetTicketReplySuggestionQuery(ticket.Id.Value),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.SuggestedCategory.ShouldBe("Billing");
        result.Value.SuggestedPriority.ShouldBe("Urgent");
        result.Value.DraftReply.ShouldBe("سلام، پرداخت شما بررسی شد.");
        result.Value.Degraded.ShouldBeFalse();
        ticket.Messages.Count.ShouldBe(1);
        ticket.Status.ShouldBe(TicketStatus.Open);
    }

    [Fact]
    public async Task Suggestion_WithInvalidJsonOrProviderFailure_FallsBackToHeuristics()
    {
        var ticket = TicketWithMessage("پرداخت من ناموفق بود");
        _tickets.GetByIdWithMessagesAsync(ticket.Id, Arg.Any<CancellationToken>()).Returns(ticket);
        _chat.CompleteAsync(Arg.Any<ChatCompletionRequest>(), Arg.Any<CancellationToken>())
            .Returns("not-json");

        var invalid = await CreateSuggestion().Handle(
            new GetTicketReplySuggestionQuery(ticket.Id.Value),
            CancellationToken.None);

        invalid.ShouldBeSuccess();
        invalid.Value.Degraded.ShouldBeTrue();
        invalid.Value.SuggestedCategory.ShouldBe("Billing");
        invalid.Value.SuggestedPriority.ShouldBe("High");
        invalid.Value.DraftReply.ShouldNotBeNullOrWhiteSpace();

        _chat.CompleteAsync(Arg.Any<ChatCompletionRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<string>(new TimeoutException("timeout")));
        var failed = await CreateSuggestion().Handle(
            new GetTicketReplySuggestionQuery(ticket.Id.Value),
            CancellationToken.None);

        failed.ShouldBeSuccess();
        failed.Value.Degraded.ShouldBeTrue();
    }

    [Fact]
    public async Task Suggestion_WhenTicketMissingOrFlagOff_ReturnsFailure()
    {
        _tickets.GetByIdWithMessagesAsync(Arg.Any<TicketId>(), Arg.Any<CancellationToken>())
            .Returns((Ticket?)null);

        var missing = await CreateSuggestion().Handle(
            new GetTicketReplySuggestionQuery(Guid.NewGuid()),
            CancellationToken.None);
        missing.ShouldFailWith(ErrorCode.NotFound);

        _features.IsEnabledAsync(FeatureFlags.AiAssistant).Returns(false);
        var disabled = await CreateSuggestion().Handle(
            new GetTicketReplySuggestionQuery(Guid.NewGuid()),
            CancellationToken.None);
        disabled.ShouldFailWith(ErrorCode.Failure);
    }

    [Fact]
    public void Validators_EnforceArticleRules()
    {
        var create = new CreateKnowledgeArticleValidator();
        create.TestValidate(new CreateKnowledgeArticleCommand("", "Policy", "متن", true))
            .ShouldHaveValidationErrorFor(x => x.Title);
        create.TestValidate(new CreateKnowledgeArticleCommand("عنوان", "", "متن", true))
            .ShouldHaveValidationErrorFor(x => x.Category);
        create.TestValidate(new CreateKnowledgeArticleCommand("عنوان", "Policy", "", true))
            .ShouldHaveValidationErrorFor(x => x.Content);
        create.TestValidate(new CreateKnowledgeArticleCommand("عنوان", "Policy", "متن", true))
            .ShouldNotHaveAnyValidationErrors();

        var update = new UpdateKnowledgeArticleValidator();
        update.TestValidate(new UpdateKnowledgeArticleCommand(Guid.Empty, "عنوان", "Policy", "متن", true))
            .ShouldHaveValidationErrorFor(x => x.Id);

        var delete = new DeleteKnowledgeArticleValidator();
        delete.TestValidate(new DeleteKnowledgeArticleCommand(Guid.Empty))
            .ShouldHaveValidationErrorFor(x => x.Id);
    }
}
