using Application.Assistant.Contracts;
using Domain.Assistant.Interfaces;
using Domain.Assistant.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Assistant.Features.Commands.DeleteKnowledgeArticle;

public sealed record DeleteKnowledgeArticleCommand(Guid Id) : ICommand;

public sealed class DeleteKnowledgeArticleHandler(
    IKnowledgeArticleRepository repository,
    IAssistantRetriever retriever,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager)
    : ICommandHandler<DeleteKnowledgeArticleCommand>
{
    public async Task<ServiceResult> Handle(DeleteKnowledgeArticleCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AiAssistant))
            return ServiceResult.Failure("قابلیت دستیار هوش مصنوعی غیرفعال است.");

        var article = await repository.GetByIdAsync(KnowledgeArticleId.From(request.Id), ct);
        if (article is null)
            return ServiceResult.NotFound("مقاله دانشنامه یافت نشد.");

        repository.Remove(article);
        await unitOfWork.SaveChangesAsync(ct);
        await retriever.RemoveArticleAsync(request.Id, ct);

        return ServiceResult.Success();
    }
}
