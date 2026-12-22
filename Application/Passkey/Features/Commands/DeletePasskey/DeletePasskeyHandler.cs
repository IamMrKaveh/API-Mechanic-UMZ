using Domain.Security.Interfaces;
using Domain.Security.ValueObjects;
using Domain.User.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Passkey.Features.Commands.DeletePasskey;

public sealed record DeletePasskeyCommand(Guid Id) : ICommand<Unit>;

public sealed class DeletePasskeyValidator : AbstractValidator<DeletePasskeyCommand>
{
    public DeletePasskeyValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("شناسه کلید دسترسی الزامی است.");
    }
}

public sealed class DeletePasskeyHandler(
    IAdminPasskeyCredentialRepository repository,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUser,
    IFeatureManager featureManager)
    : ICommandHandler<DeletePasskeyCommand, Unit>
{
    public async Task<ServiceResult<Unit>> Handle(DeletePasskeyCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AdminPasskey))
            return ServiceResult<Unit>.NotFound("ورود امن ادمین غیرفعال است.");

        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
            return ServiceResult<Unit>.Unauthorized("کاربر احراز هویت نشده است.");

        if (!currentUser.IsAdmin)
            return ServiceResult<Unit>.Forbidden("فقط ادمین می‌تواند کلید دسترسی حذف کند.");

        var userId = UserId.From(currentUser.UserId.Value);
        var credential = await repository.GetByIdAsync(AdminPasskeyCredentialId.From(request.Id), ct);
        if (credential is null || credential.UserId != userId)
            return ServiceResult<Unit>.NotFound("کلید دسترسی یافت نشد.");

        if (await featureManager.IsEnabledAsync(FeatureFlags.AdminPasskeyRequired))
        {
            var count = await repository.CountByUserIdAsync(userId, ct);
            if (count <= 1)
                return ServiceResult<Unit>.Failure(
                    "حذف آخرین کلید دسترسی وقتی ورود اجباری با کلید دسترسی فعال است مجاز نیست.",
                    ErrorType.BusinessRule);
        }

        repository.Remove(credential);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<Unit>.Success(Unit.Value);
    }
}
