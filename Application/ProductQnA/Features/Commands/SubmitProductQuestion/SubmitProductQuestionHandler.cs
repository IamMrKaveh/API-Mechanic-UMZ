using Application.ProductQnA.Contracts;
using Application.ProductQnA.Features.Shared;
using Domain.Product.Interfaces;
using Domain.Product.ValueObjects;
using Domain.ProductQnA.Aggregates;
using Domain.ProductQnA.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.ProductQnA.Features.Commands.SubmitProductQuestion;

public sealed record SubmitProductQuestionCommand(Guid ProductId, string Body)
    : ICommand<ProductQuestionDto>;

public sealed class SubmitProductQuestionHandler(
    IProductQuestionRepository repository,
    IProductRepository productRepository,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUser,
    IFeatureManager featureManager)
    : ICommandHandler<SubmitProductQuestionCommand, ProductQuestionDto>
{
    private const int DailyPendingLimit = 5;

    public async Task<ServiceResult<ProductQuestionDto>> Handle(
        SubmitProductQuestionCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ProductQnA))
            return ServiceResult<ProductQuestionDto>.Failure("پرسش و پاسخ محصول غیرفعال است.");

        if (currentUser.UserId is null)
            return ServiceResult<ProductQuestionDto>.Unauthorized("برای ثبت پرسش ابتدا وارد شوید.");

        var productId = ProductId.From(request.ProductId);
        var product = await productRepository.GetByIdAsync(productId, ct);
        if (product is null)
            return ServiceResult<ProductQuestionDto>.NotFound("محصول یافت نشد.");

        var userId = UserId.From(currentUser.UserId.Value);
        var since = DateTime.UtcNow.AddDays(-1);
        var pendingCount = await repository.CountPendingByUserSinceAsync(userId, since, ct);
        if (pendingCount >= DailyPendingLimit)
            return ServiceResult<ProductQuestionDto>.Failure(
                "حداکثر ۵ پرسش در انتظار تأیید در روز مجاز است.");

        var question = ProductQuestion.Create(productId, userId, request.Body);
        await repository.AddAsync(question, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<ProductQuestionDto>.Success(ProductQuestionMapper.ToDto(question));
    }
}
