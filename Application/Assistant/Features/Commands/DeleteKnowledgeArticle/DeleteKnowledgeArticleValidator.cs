namespace Application.Assistant.Features.Commands.DeleteKnowledgeArticle;

public sealed class DeleteKnowledgeArticleValidator : AbstractValidator<DeleteKnowledgeArticleCommand>
{
    public DeleteKnowledgeArticleValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("شناسه مقاله دانشنامه الزامی است.");
    }
}
