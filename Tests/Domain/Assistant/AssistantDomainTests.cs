using Domain.Assistant.Aggregates;
using Domain.Assistant.Enums;
using Domain.Assistant.ValueObjects;
using Domain.Support.ValueObjects;
using Domain.User.ValueObjects;
using SharedKernel.Exceptions;

namespace Tests.Domain.Assistant;

public class AssistantDomainTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void KnowledgeArticle_CreateTrimsAndPublishes()
    {
        var article = KnowledgeArticle.Create("  سیاست ارسال  ", " FAQ ", "  ارسال دو روزه  ", true, Now);

        article.Id.Value.ShouldNotBe(Guid.Empty);
        article.Title.ShouldBe("سیاست ارسال");
        article.Category.ShouldBe("FAQ");
        article.Content.ShouldBe("ارسال دو روزه");
        article.IsPublished.ShouldBeTrue();
        article.CreatedAt.ShouldBe(Now);
        article.UpdatedAt.ShouldBe(Now);
    }

    [Theory]
    [InlineData("", "FAQ", "متن")]
    [InlineData("عنوان", "", "متن")]
    [InlineData("عنوان", "FAQ", "")]
    public void KnowledgeArticle_CreateRejectsMissingFields(string title, string category, string content)
    {
        Should.Throw<DomainException>(() => KnowledgeArticle.Create(title, category, content, true, Now));
    }

    [Fact]
    public void KnowledgeArticle_RejectsTooLongFields()
    {
        Should.Throw<DomainException>(() =>
            KnowledgeArticle.Create(new string('a', KnowledgeArticle.MaxTitleLength + 1), "FAQ", "متن", true, Now));
        Should.Throw<DomainException>(() =>
            KnowledgeArticle.Create("عنوان", new string('a', KnowledgeArticle.MaxCategoryLength + 1), "متن", true, Now));
        Should.Throw<DomainException>(() =>
            KnowledgeArticle.Create("عنوان", "FAQ", new string('a', KnowledgeArticle.MaxContentLength + 1), true, Now));
    }

    [Fact]
    public void KnowledgeArticle_UpdateChangesFieldsAndVersion()
    {
        var article = KnowledgeArticle.Create("عنوان", "FAQ", "متن", true, Now);

        article.Update("عنوان جدید", "Policy", "متن جدید", false, Now.AddMinutes(5));

        article.Title.ShouldBe("عنوان جدید");
        article.Category.ShouldBe("Policy");
        article.Content.ShouldBe("متن جدید");
        article.IsPublished.ShouldBeFalse();
        article.UpdatedAt.ShouldBe(Now.AddMinutes(5));
        article.Version.ShouldBe(1);
    }

    [Fact]
    public void KnowledgeArticle_SetPublishedIsIdempotent()
    {
        var article = KnowledgeArticle.Create("عنوان", "FAQ", "متن", true, Now);

        article.SetPublished(true, Now.AddMinutes(1));

        article.Version.ShouldBe(0);
        article.UpdatedAt.ShouldBe(Now);

        article.SetPublished(false, Now.AddMinutes(2));
        article.IsPublished.ShouldBeFalse();
        article.Version.ShouldBe(1);
    }

    [Fact]
    public void Conversation_StartRequiresUser()
    {
        Should.Throw<DomainException>(() => Conversation.Start(null!, Now));
    }

    [Fact]
    public void Conversation_AddMessageAppendsAndUpdatesTimestamps()
    {
        var user = UserId.NewId();
        var conversation = Conversation.Start(user, Now);

        var message = conversation.AddMessage(
            ConversationRole.User,
            "  سلام  ",
            null,
            4,
            false,
            Now.AddMinutes(1));

        message.ConversationId.ShouldBe(conversation.Id);
        message.Content.ShouldBe("سلام");
        message.Role.ShouldBe(ConversationRole.User);
        message.TokenCount.ShouldBe(4);
        message.Degraded.ShouldBeFalse();
        conversation.Messages.Count.ShouldBe(1);
        conversation.LastMessageAt.ShouldBe(Now.AddMinutes(1));
        conversation.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void Conversation_AddMessageRejectsEmptyOrTooLongContent()
    {
        var conversation = Conversation.Start(UserId.NewId(), Now);

        Should.Throw<DomainException>(() =>
            conversation.AddMessage(ConversationRole.User, "   ", null, 0, false, Now));
        Should.Throw<DomainException>(() =>
            conversation.AddMessage(
                ConversationRole.User,
                new string('a', Conversation.MaxMessageLength + 1),
                null,
                0,
                false,
                Now));
    }

    [Fact]
    public void Conversation_AddMessageTruncatesSourcesJson()
    {
        var conversation = Conversation.Start(UserId.NewId(), Now);
        var longSources = new string('x', Conversation.MaxSourcesLength + 50);

        var message = conversation.AddMessage(
            ConversationRole.Assistant,
            "پاسخ",
            longSources,
            2,
            false,
            Now);

        message.SourcesJson!.Length.ShouldBe(Conversation.MaxSourcesLength);
    }

    [Fact]
    public void Conversation_MarkHandedOffSetsTicketOnce()
    {
        var conversation = Conversation.Start(UserId.NewId(), Now);
        var firstTicket = TicketId.NewId();
        var secondTicket = TicketId.NewId();

        conversation.MarkHandedOff(firstTicket, Now.AddMinutes(1));
        conversation.MarkHandedOff(secondTicket, Now.AddMinutes(2));

        conversation.IsHandedOff.ShouldBeTrue();
        conversation.TicketId.ShouldBe(firstTicket);
        conversation.UpdatedAt.ShouldBe(Now.AddMinutes(1));
        conversation.Version.ShouldBe(1);
        Should.Throw<DomainException>(() => conversation.MarkHandedOff(null!, Now));
    }
}
