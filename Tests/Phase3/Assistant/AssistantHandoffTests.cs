using Application.Assistant.Contracts;
using Application.Assistant.Features.Commands.HandoffConversation;
using Domain.Assistant.Aggregates;
using Domain.Assistant.Enums;
using Domain.Assistant.Interfaces;
using Domain.Assistant.ValueObjects;
using Domain.Support.Aggregates;
using Domain.Support.Enums;
using Domain.Support.Interfaces;
using Domain.Support.ValueObjects;
using Domain.User.ValueObjects;
using FluentValidation.TestHelper;
using SharedContracts.FeatureManagement;
using SharedKernel.ValueObjects;

namespace Tests.Phase3.Assistant;

public class AssistantHandoffTests : HandlerTestBase
{
    private static readonly DateTime Now = new(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc);

    private readonly IConversationRepository _conversations = Substitute.For<IConversationRepository>();
    private readonly ITicketRepository _tickets = Substitute.For<ITicketRepository>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();

    public AssistantHandoffTests()
    {
        SetUtcNow(Now);
        _features.IsEnabledAsync(FeatureFlags.AiAssistant).Returns(true);
    }

    private HandoffConversationHandler Create() => new(
        _conversations,
        _tickets,
        UnitOfWork,
        AuditService,
        CurrentUserService,
        _features,
        DateTimeProvider);

    private static Conversation ConversationFor(Guid userId, bool handedOff = false)
    {
        var conversation = Conversation.Start(UserId.From(userId), Now);
        conversation.AddMessage(ConversationRole.User, "سفارش من کجاست؟", null, 4, false, Now);
        conversation.AddMessage(ConversationRole.Assistant, "لطفاً شماره سفارش را بفرستید.", null, 6, false, Now);
        if (handedOff)
            conversation.MarkHandedOff(TicketId.NewId(), Now);
        return conversation;
    }

    [Fact]
    public async Task Handoff_CreatesATicketWithTheTranscriptAndMarksTheConversation()
    {
        var userId = AuthenticateAs();
        var conversation = ConversationFor(userId);
        _conversations.GetByIdWithMessagesAsync(conversation.Id, Arg.Any<CancellationToken>())
            .Returns(conversation);
        Ticket? added = null;
        await _tickets.AddAsync(Arg.Do<Ticket>(t => added = t), Arg.Any<CancellationToken>());

        var result = await Create().Handle(
            new HandoffConversationCommand(conversation.Id.Value, true, "پیگیری سفارش"),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.TicketId.ShouldNotBe(Guid.Empty);
        result.Value.TicketSubject.ShouldBe("پیگیری سفارش");
        added.ShouldNotBeNull();
        added!.CustomerId.ShouldBe(UserId.From(userId));
        added.Subject.ShouldBe("پیگیری سفارش");
        added.Category.Value.ShouldBe("Order");
        added.Messages.Count.ShouldBe(1);
        added.Messages[0].Content.ShouldContain("کاربر: سفارش من کجاست؟");
        added.Messages[0].Content.ShouldContain("دستیار: لطفاً شماره سفارش را بفرستید.");
        added.Messages[0].SenderType.ShouldBe(TicketMessageSenderType.Customer);
        conversation.IsHandedOff.ShouldBeTrue();
        conversation.TicketId!.Value.ShouldBe(added.Id.Value);
        _conversations.Received(1).Update(conversation);
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await AuditService.Received(1).LogAsync(
            "Assistant",
            "HandoffConversation",
            Arg.Any<IpAddress>(),
            UserId.From(userId),
            "Ticket",
            added.Id.Value.ToString(),
            Arg.Is<string?>(details => details != null && details.Contains("conversation=")),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handoff_DerivesTheSubjectFromTheFirstUserMessage()
    {
        var userId = AuthenticateAs();
        var conversation = ConversationFor(userId);
        _conversations.GetByIdWithMessagesAsync(conversation.Id, Arg.Any<CancellationToken>())
            .Returns(conversation);

        var result = await Create().Handle(
            new HandoffConversationCommand(conversation.Id.Value, true, null),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.TicketSubject.ShouldBe("سفارش من کجاست؟");
    }

    [Fact]
    public async Task Handoff_WithoutConsent_ReturnsValidation()
    {
        AuthenticateAs();

        var result = await Create().Handle(
            new HandoffConversationCommand(Guid.NewGuid(), false, null),
            CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Validation);
        await _tickets.DidNotReceive().AddAsync(Arg.Any<Ticket>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handoff_WhenAlreadyHandedOff_ReturnsTheExistingTicket()
    {
        var userId = AuthenticateAs();
        var conversation = ConversationFor(userId, handedOff: true);
        var existingTicketId = conversation.TicketId!;
        _conversations.GetByIdWithMessagesAsync(conversation.Id, Arg.Any<CancellationToken>())
            .Returns(conversation);
        _tickets.GetByIdAsync(existingTicketId, Arg.Any<CancellationToken>())
            .Returns(new TicketBuilder().WithId(existingTicketId).WithSubject("تیکت قبلی").Build());

        var result = await Create().Handle(
            new HandoffConversationCommand(conversation.Id.Value, true, null),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.TicketId.ShouldBe(existingTicketId.Value);
        result.Value.TicketSubject.ShouldBe("تیکت قبلی");
        await _tickets.DidNotReceive().AddAsync(Arg.Any<Ticket>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handoff_ForAnotherUsersConversation_ReturnsNotFound()
    {
        AuthenticateAs();
        var conversation = ConversationFor(Guid.NewGuid());
        _conversations.GetByIdWithMessagesAsync(conversation.Id, Arg.Any<CancellationToken>())
            .Returns(conversation);

        var result = await Create().Handle(
            new HandoffConversationCommand(conversation.Id.Value, true, null),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.NotFound);
        await _tickets.DidNotReceive().AddAsync(Arg.Any<Ticket>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handoff_WhenFlagDisabled_ReturnsFailure()
    {
        AuthenticateAs();
        _features.IsEnabledAsync(FeatureFlags.AiAssistant).Returns(false);

        var result = await Create().Handle(
            new HandoffConversationCommand(Guid.NewGuid(), true, null),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Failure);
    }

    [Fact]
    public void Validator_RequiresConsentAndValidIds()
    {
        var validator = new HandoffConversationValidator();

        validator.TestValidate(new HandoffConversationCommand(Guid.Empty, true, null))
            .ShouldHaveValidationErrorFor(x => x.ConversationId);
        validator.TestValidate(new HandoffConversationCommand(Guid.NewGuid(), false, null))
            .ShouldHaveValidationErrorFor(x => x.Consent);
        validator.TestValidate(new HandoffConversationCommand(Guid.NewGuid(), true, new string('a', 151)))
            .ShouldHaveValidationErrorFor(x => x.Subject);
        validator.TestValidate(new HandoffConversationCommand(Guid.NewGuid(), true, "پیگیری"))
            .ShouldNotHaveAnyValidationErrors();
    }
}
