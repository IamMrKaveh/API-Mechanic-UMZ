using Domain.ProductQnA.Interfaces;
using Domain.ProductQnA.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.ProductQnA.Features.Commands.ModerateAnswer;

public sealed record ModerateAnswerCommand(Guid QuestionId, Guid AnswerId, string Status) : ICommand;

public sealed class ModerateAnswerHandler(
    IProductQuestionRepository repository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IFeatureManager featureManager)
    : ICommandHandler<ModerateAnswerCommand>
{
    public async Task<ServiceResult> Handle(ModerateAnswerCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ProductQnA))
            return ServiceResult.Failure("پرسش و پاسخ محصول غیرفعال است.");

        var question = await repository.GetByIdWithAnswersAsync(
            QuestionId.From(request.QuestionId), ct);
        if (question is null)
            return ServiceResult.NotFound("پرسش یافت نشد.");

        var answerId = AnswerId.From(request.AnswerId);
        var now = dateTimeProvider.UtcNow;
        if (string.Equals(request.Status, "Approved", StringComparison.OrdinalIgnoreCase))
            question.ApproveAnswer(answerId, now);
        else if (string.Equals(request.Status, "Rejected", StringComparison.OrdinalIgnoreCase))
            question.RejectAnswer(answerId, now);
        else
            return ServiceResult.Validation("وضعیت پاسخ نامعتبر است.");

        repository.Update(question);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }
}
