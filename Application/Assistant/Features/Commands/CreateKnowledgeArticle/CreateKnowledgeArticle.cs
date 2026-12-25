using Application.Assistant.Contracts;
using Application.Assistant.Features.Commands;
using Application.Assistant.Features.Shared;
using Domain.Assistant.Aggregates;
using Domain.Assistant.Interfaces;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Assistant.Features.Commands.CreateKnowledgeArticle;

public sealed record CreateKnowledgeArticleCommand(
    string Title,
    string Category,
    string Content,
    bool IsPublished) : ICommand<KnowledgeArticleDto>;

public sealed class CreateKnowledgeArticleHandler(
    IKnowledgeArticleRepository repository,
    IAssistantRetriever retriever,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<CreateKnowledgeArticleCommand, KnowledgeArticleDto>
{
    public async Task<ServiceResult<KnowledgeArticleDto>> Handle(
        CreateKnowledgeArticleCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AiAssistant))
            return ServiceResult<KnowledgeArticleDto>.Failure("قابلیت دستیار هوش مصنوعی غیرفعال است.");

        KnowledgeArticle article;
        try
        {
            article = KnowledgeArticle.Create(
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

        await repository.AddAsync(article, ct);
        await unitOfWork.SaveChangesAsync(ct);
        await retriever.IndexArticleAsync(article, ct);

        return ServiceResult<KnowledgeArticleDto>.Success(AssistantMapper.ToDto(article));
    }
}
