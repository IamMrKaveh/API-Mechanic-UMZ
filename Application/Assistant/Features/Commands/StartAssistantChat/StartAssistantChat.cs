using Application.Assistant.Contracts;
using Application.Common.Interfaces;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Assistant.Features.Commands.StartAssistantChat;

public sealed record StartAssistantChatCommand(
    Guid? ConversationId,
    string Message) : ICommand<AssistantChatSession>, IBypassTransactionBehavior;

public sealed class StartAssistantChatHandler(
    IAssistantChatService chatService,
    IFeatureManager featureManager)
    : ICommandHandler<StartAssistantChatCommand, AssistantChatSession>
{
    public async Task<ServiceResult<AssistantChatSession>> Handle(
        StartAssistantChatCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AiAssistant))
            return ServiceResult<AssistantChatSession>.Failure("قابلیت دستیار هوش مصنوعی غیرفعال است.");

        return await chatService.PrepareAsync(request.ConversationId, request.Message, ct);
    }
}
