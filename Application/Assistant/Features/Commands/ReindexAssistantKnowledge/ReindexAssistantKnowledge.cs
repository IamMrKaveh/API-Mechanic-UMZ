using Application.Assistant.Contracts;
using Application.Assistant.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Assistant.Features.Commands.ReindexAssistantKnowledge;

public sealed record ReindexAssistantKnowledgeCommand : ICommand<AssistantReindexDto>;

public sealed class ReindexAssistantKnowledgeHandler(
    IAssistantRetriever retriever,
    IFeatureManager featureManager)
    : ICommandHandler<ReindexAssistantKnowledgeCommand, AssistantReindexDto>
{
    public async Task<ServiceResult<AssistantReindexDto>> Handle(
        ReindexAssistantKnowledgeCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AiAssistant))
            return ServiceResult<AssistantReindexDto>.Failure("قابلیت دستیار هوش مصنوعی غیرفعال است.");

        var result = await retriever.ReindexAsync(ct);
        if (result.IsFailure)
            return ServiceResult<AssistantReindexDto>.Failure(result.Error);

        return ServiceResult<AssistantReindexDto>.Success(new AssistantReindexDto
        {
            IndexedCount = result.Value
        });
    }
}
