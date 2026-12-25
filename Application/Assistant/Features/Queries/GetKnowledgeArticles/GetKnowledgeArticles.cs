using Application.Assistant.Features.Commands;
using Application.Assistant.Features.Shared;
using Domain.Assistant.Interfaces;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Assistant.Features.Queries.GetKnowledgeArticles;

public sealed record GetKnowledgeArticlesQuery : IQuery<IReadOnlyList<KnowledgeArticleDto>>;

public sealed class GetKnowledgeArticlesHandler(
    IKnowledgeArticleRepository repository,
    IFeatureManager featureManager)
    : IQueryHandler<GetKnowledgeArticlesQuery, IReadOnlyList<KnowledgeArticleDto>>
{
    public async Task<ServiceResult<IReadOnlyList<KnowledgeArticleDto>>> Handle(
        GetKnowledgeArticlesQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AiAssistant))
            return ServiceResult<IReadOnlyList<KnowledgeArticleDto>>.Failure(
                "قابلیت دستیار هوش مصنوعی غیرفعال است.");

        var articles = await repository.ListAllAsync(ct);
        return ServiceResult<IReadOnlyList<KnowledgeArticleDto>>.Success(
            articles.Select(AssistantMapper.ToDto).ToList());
    }
}
