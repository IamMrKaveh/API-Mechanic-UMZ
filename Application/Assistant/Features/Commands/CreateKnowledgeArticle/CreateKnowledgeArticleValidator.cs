using Domain.Assistant.Aggregates;

namespace Application.Assistant.Features.Commands.CreateKnowledgeArticle;

public sealed class CreateKnowledgeArticleValidator : AbstractValidator<CreateKnowledgeArticleCommand>
{
    public CreateKnowledgeArticleValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("عنوان مقاله دانشنامه الزامی است.")
            .MaximumLength(KnowledgeArticle.MaxTitleLength)
            .WithMessage($"عنوان مقاله حداکثر {KnowledgeArticle.MaxTitleLength} نویسه است.");

        RuleFor(x => x.Category)
            .NotEmpty().WithMessage("دسته‌بندی مقاله دانشنامه الزامی است.")
            .MaximumLength(KnowledgeArticle.MaxCategoryLength)
            .WithMessage($"دسته‌بندی مقاله حداکثر {KnowledgeArticle.MaxCategoryLength} نویسه است.");

        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("متن مقاله دانشنامه الزامی است.")
            .MaximumLength(KnowledgeArticle.MaxContentLength)
            .WithMessage($"متن مقاله حداکثر {KnowledgeArticle.MaxContentLength} نویسه است.");
    }
}
