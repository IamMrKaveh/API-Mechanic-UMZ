using Application.Assistant.Contracts;
using Application.Assistant.Features.Shared;
using Application.Assistant.Services;
using Domain.Assistant.Interfaces;
using Domain.Assistant.ValueObjects;
using Domain.Support.Aggregates;
using Domain.Support.Enums;
using Domain.Support.Interfaces;
using Domain.Support.ValueObjects;
using Domain.User.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;
using SharedKernel.ValueObjects;

namespace Application.Assistant.Features.Commands.HandoffConversation;

public sealed record HandoffConversationCommand(
    Guid ConversationId,
    bool Consent,
    string? Subject) : ICommand<AssistantHandoffDto>;

public sealed class HandoffConversationHandler(
    IConversationRepository conversationRepository,
    ITicketRepository ticketRepository,
    IUnitOfWork unitOfWork,
    IAuditService auditService,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<HandoffConversationCommand, AssistantHandoffDto>
{
    private const int MaxTranscriptLength = 4_900;
    private const int MaxSubjectLength = 150;

    public async Task<ServiceResult<AssistantHandoffDto>> Handle(
        HandoffConversationCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AiAssistant))
            return ServiceResult<AssistantHandoffDto>.Failure("قابلیت دستیار هوش مصنوعی غیرفعال است.");

        if (!request.Consent)
            return ServiceResult<AssistantHandoffDto>.Validation("برای ثبت تیکت، رضایت کاربر به انتقال گفتگو الزامی است.");

        if (currentUserService.UserId is not { } userId)
            return ServiceResult<AssistantHandoffDto>.Unauthorized();

        var userKey = UserId.From(userId);
        var conversation = await conversationRepository.GetByIdWithMessagesAsync(
            ConversationId.From(request.ConversationId),
            ct);

        if (conversation is null || conversation.UserId != userKey)
            return ServiceResult<AssistantHandoffDto>.NotFound("گفتگو یافت نشد.");

        if (conversation.TicketId is { } existingTicketId)
        {
            var existing = await ticketRepository.GetByIdAsync(existingTicketId, ct);
            return ServiceResult<AssistantHandoffDto>.Success(new AssistantHandoffDto
            {
                TicketId = existingTicketId.Value,
                TicketSubject = existing?.Subject ?? "درخواست پشتیبانی"
            });
        }

        var now = dateTimeProvider.UtcNow;
        var transcript = BuildTranscript(conversation);
        var subjectSource = string.IsNullOrWhiteSpace(request.Subject)
            ? conversation.Messages.FirstOrDefault(m => m.Role == Domain.Assistant.Enums.ConversationRole.User)?.Content
            : request.Subject;
        var subject = NormalizeSubject(subjectSource);
        var category = AssistantTicketClassifier.SuggestCategory(transcript);
        var priority = AssistantTicketClassifier.SuggestPriority(transcript);

        var ticket = Ticket.Open(
            TicketId.NewId(),
            userKey,
            subject,
            TicketCategory.Create(category),
            TicketPriority.FromString(priority));

        ticket.AddMessage(
            TicketMessageId.NewId(),
            userKey,
            TicketMessageSenderType.Customer,
            transcript,
            now);

        await ticketRepository.AddAsync(ticket, ct);
        conversation.MarkHandedOff(ticket.Id, now);
        conversationRepository.Update(conversation);
        await unitOfWork.SaveChangesAsync(ct);

        await auditService.LogAsync(
            "Assistant",
            "HandoffConversation",
            IpAddress.Unknown,
            userKey,
            entityType: "Ticket",
            entityId: ticket.Id.Value.ToString(),
            details: $"conversation={conversation.Id.Value}",
            ct: ct);

        return ServiceResult<AssistantHandoffDto>.Success(new AssistantHandoffDto
        {
            TicketId = ticket.Id.Value,
            TicketSubject = ticket.Subject
        });
    }

    private static string BuildTranscript(Domain.Assistant.Aggregates.Conversation conversation)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var message in conversation.Messages)
        {
            var label = message.Role == Domain.Assistant.Enums.ConversationRole.Assistant ? "دستیار" : "کاربر";
            var line = $"{label}: {message.Content}";
            if (builder.Length + line.Length + 2 > MaxTranscriptLength)
                break;

            builder.AppendLine(line);
        }

        var transcript = builder.ToString().Trim();
        return string.IsNullOrWhiteSpace(transcript) ? "گفتگو بدون پیام" : transcript;
    }

    private static string NormalizeSubject(string? value)
    {
        var subject = value?.Trim();
        if (string.IsNullOrWhiteSpace(subject))
            return "درخواست پشتیبانی از دستیار";

        var firstLine = subject.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim()
            ?? "درخواست پشتیبانی از دستیار";

        return firstLine.Length <= MaxSubjectLength ? firstLine : firstLine[..MaxSubjectLength];
    }
}
