using Application.ProductQnA.Features.Shared;
using Domain.ProductQnA.Enums;
using Domain.ProductQnA.Interfaces;
using Domain.ProductQnA.ValueObjects;
using Domain.Review.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.ProductQnA.Features.Commands.AnswerQuestion;

public sealed record AnswerQuestionCommand(Guid QuestionId, string Body)
    : ICommand<ProductAnswerDto>;

public sealed class AnswerQuestionHandler(
    IProductQuestionRepository repository,
    IPurchaseVerificationService purchaseVerificationService,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUser,
    IFeatureManager featureManager)
    : ICommandHandler<AnswerQuestionCommand, ProductAnswerDto>
{
    public async Task<ServiceResult<ProductAnswerDto>> Handle(
        AnswerQuestionCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ProductQnA))
            return ServiceResult<ProductAnswerDto>.Failure("پرسش و پاسخ محصول غیرفعال است.");

        if (currentUser.UserId is null)
            return ServiceResult<ProductAnswerDto>.Unauthorized("برای ثبت پاسخ ابتدا وارد شوید.");

        var questionId = QuestionId.From(request.QuestionId);
        var question = await repository.GetByIdWithAnswersAsync(questionId, ct);
        if (question is null)
            return ServiceResult<ProductAnswerDto>.NotFound("پرسش یافت نشد.");

        var userId = UserId.From(currentUser.UserId.Value);
        AnswerAuthorKind authorKind;
        if (currentUser.IsAdmin)
        {
            authorKind = AnswerAuthorKind.Admin;
        }
        else
        {
            var purchased = await purchaseVerificationService
                .UserHasPurchasedProductAsync(userId, question.ProductId, ct);
            if (!purchased)
                return ServiceResult<ProductAnswerDto>.Forbidden(
                    "فقط مدیر یا خریدار تأییدشده می‌تواند پاسخ دهد.");

            authorKind = AnswerAuthorKind.VerifiedBuyer;
        }

        var answer = question.Answer(userId, authorKind, request.Body);
        repository.Update(question);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<ProductAnswerDto>.Success(ProductQuestionMapper.ToDto(answer));
    }
}
