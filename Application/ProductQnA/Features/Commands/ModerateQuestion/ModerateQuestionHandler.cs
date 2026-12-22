using Domain.ProductQnA.Interfaces;
using Domain.ProductQnA.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.ProductQnA.Features.Commands.ModerateQuestion;

public sealed record ModerateQuestionCommand(Guid QuestionId, string Status) : ICommand;

public sealed class ModerateQuestionHandler(
    IProductQuestionRepository repository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IFeatureManager featureManager)
    : ICommandHandler<ModerateQuestionCommand>
{
    public async Task<ServiceResult> Handle(ModerateQuestionCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ProductQnA))
            return ServiceResult.Failure("پرسش و پاسخ محصول غیرفعال است.");

        var questionId = QuestionId.From(request.QuestionId);
        var question = await repository.GetByIdWithAnswersAsync(questionId, ct);
        if (question is null)
            return ServiceResult.NotFound("پرسش یافت نشد.");

        var now = dateTimeProvider.UtcNow;
        if (string.Equals(request.Status, "Approved", StringComparison.OrdinalIgnoreCase))
            question.Approve(now);
        else if (string.Equals(request.Status, "Rejected", StringComparison.OrdinalIgnoreCase))
            question.Reject(now);
        else
            return ServiceResult.Validation("وضعیت پرسش نامعتبر است.");

        repository.Update(question);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }
}
