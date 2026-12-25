using Application.Assistant.Contracts;
using Application.Assistant.Features.Shared;
using Domain.Assistant.Interfaces;
using Domain.Assistant.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Assistant.Features.Commands.UpdateKnowledgeArticle;

public sealed record UpdateKnowledgeArticleCommand(
    Guid Id,
    string Title,
    string Category,
    string Content,
    bool IsPublished) : ICommand<KnowledgeArticleDto>;

public sealed class UpdateKnowledgeArticleHandler(
    IKnowledgeArticleRepository repository,
    IAssistantRetriever retriever,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<UpdateKnowledgeArticleCommand, KnowledgeArticleDto>
{
    public async Task<ServiceResult<KnowledgeArticleDto>> Handle(
        UpdateKnowledgeArticleCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AiAssistant))
            return ServiceResult<KnowledgeArticleDto>.Failure("قابلیت دستیار هوش مصنوعی غیرفعال است.");

        var article = await repository.GetByIdAsync(KnowledgeArticleId.From(request.Id), ct);
        if (article is null)
            return ServiceResult<KnowledgeArticleDto>.NotFound("مقاله دانشنامه یافت نشد.");

        try
        {
            article.Update(
                request.Title,
                request.Category,
                request.Content,
                request.IsPublished,
                dateTimeProvider.UtcNow);
        }
        catch (DomainException ex)
        {
            return ServiceResult<KnowledgeArticleDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        repository.Update(article);
        await unitOfWork.SaveChangesAsync(ct);
        await retriever.IndexArticleAsync(article, ct);

        return ServiceResult<KnowledgeArticleDto>.Success(AssistantMapper.ToDto(article));
    }
}
