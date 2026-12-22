using Application.Passkey.Contracts;
using Application.Passkey.Features.Shared;
using Application.Passkey.Options;
using Application.Passkey.Services;
using Domain.Security.Aggregates;
using Domain.Security.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Passkey.Features.Commands.CompletePasskeyRegistration;

public sealed record CompletePasskeyRegistrationCommand(
    string FlowId,
    string? Name,
    PasskeyRegistrationResponseDto Response) : ICommand<PasskeyCredentialDto>;

public sealed class CompletePasskeyRegistrationValidator : AbstractValidator<CompletePasskeyRegistrationCommand>
{
    public CompletePasskeyRegistrationValidator()
    {
        RuleFor(x => x.FlowId)
            .NotEmpty().WithMessage("شناسه جریان ثبت کلید دسترسی الزامی است.")
            .MaximumLength(64).WithMessage("شناسه جریان ثبت کلید دسترسی نامعتبر است.");

        RuleFor(x => x.Name)
            .MaximumLength(100).WithMessage("نام کلید دسترسی نباید بیش از ۱۰۰ کاراکتر باشد.");

        RuleFor(x => x.Response).NotNull().WithMessage("پاسخ کلید دسترسی الزامی است.");
        RuleFor(x => x.Response.Id).NotEmpty().WithMessage("شناسه کلید دسترسی الزامی است.");
        RuleFor(x => x.Response.RawId).NotEmpty().WithMessage("شناسه خام کلید دسترسی الزامی است.");
        RuleFor(x => x.Response.ClientDataJson).NotEmpty().WithMessage("داده کلاینت کلید دسترسی الزامی است.");
        RuleFor(x => x.Response.AttestationObject).NotEmpty().WithMessage("شیء گواهی کلید دسترسی الزامی است.");
    }
}

public sealed class CompletePasskeyRegistrationHandler(
    IAdminPasskeyCredentialRepository repository,
    IPasskeyChallengeStore challengeStore,
    IPasskeyService passkeyService,
    ICurrentUserService currentUser,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IOptions<PasskeyOptions> options,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<CompletePasskeyRegistrationCommand, PasskeyCredentialDto>
{
    private readonly PasskeyOptions _options = options.Value;

    public async Task<ServiceResult<PasskeyCredentialDto>> Handle(
        CompletePasskeyRegistrationCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AdminPasskey))
            return ServiceResult<PasskeyCredentialDto>.NotFound("ورود امن ادمین غیرفعال است.");

        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
            return ServiceResult<PasskeyCredentialDto>.Unauthorized("کاربر احراز هویت نشده است.");

        if (!currentUser.IsAdmin)
            return ServiceResult<PasskeyCredentialDto>.Forbidden("فقط ادمین می‌تواند کلید دسترسی ثبت کند.");

        if (!PasskeyAccess.IsRecentlyAuthenticated(
                currentUser.AuthenticatedAt,
                dateTimeProvider.UtcNow,
                _options.ReauthWindowMinutes))
            return ServiceResult<PasskeyCredentialDto>.Forbidden(
                "برای ثبت کلید دسترسی باید در پنج دقیقه گذشته وارد شده باشید.");

        var optionsJson = await challengeStore.ConsumeAsync($"passkey:register:{request.FlowId}", ct);
        if (string.IsNullOrWhiteSpace(optionsJson))
            return ServiceResult<PasskeyCredentialDto>.Failure("چالش ثبت کلید دسترسی منقضی یا نامعتبر است.");

        var verification = await passkeyService.VerifyRegistrationAsync(
            optionsJson,
            request.Response,
            async credentialId => await repository.GetByCredentialIdAsync(credentialId, ct) is null,
            ct);

        if (!verification.Success)
            return ServiceResult<PasskeyCredentialDto>.Failure("اعتبارسنجی کلید دسترسی ناموفق بود.");

        var userId = UserId.From(currentUser.UserId.Value);
        var credential = AdminPasskeyCredential.Create(
            userId,
            verification.CredentialId,
            verification.PublicKey,
            verification.SignCount,
            verification.AaGuid,
            request.Name,
            dateTimeProvider.UtcNow);

        await repository.AddAsync(credential, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<PasskeyCredentialDto>.Success(new PasskeyCredentialDto(
            credential.Id.Value,
            credential.Name,
            credential.AaGuid,
            credential.CreatedAt,
            credential.LastUsedAt,
            credential.SignCount));
    }
}
