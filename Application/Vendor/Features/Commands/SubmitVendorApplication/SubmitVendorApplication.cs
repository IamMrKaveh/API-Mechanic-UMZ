using Application.Security.Contracts;
using Application.Vendor.Features.Shared;
using Domain.Vendor.Interfaces;
using VendorAggregate = Domain.Vendor.Aggregates.Vendor;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Vendor.Features.Commands.SubmitVendorApplication;

public sealed record SubmitVendorApplicationCommand(
    string Name,
    string LegalName,
    string TaxIdentifier,
    string? EconomicCode,
    string Address,
    string PostalCode,
    string PhoneNumber,
    string? Email) : ICommand<VendorDto>, IHasUniqueConstraintMapping
{
    public string? MapUniqueConstraintViolation(string? constraintName) =>
        VendorCommandRules.MapTaxIdentifierConstraint(constraintName);
}

public sealed class SubmitVendorApplicationHandler(
    IVendorRepository repository,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IRateLimitService rateLimitService,
    IAuditService auditService,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<SubmitVendorApplicationCommand, VendorDto>
{
    public async Task<ServiceResult<VendorDto>> Handle(
        SubmitVendorApplicationCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Marketplace))
            return ServiceResult<VendorDto>.Failure(VendorCommandRules.DisabledMessage);

        if (currentUserService.UserId is not { } userId || userId == Guid.Empty)
            return ServiceResult<VendorDto>.Unauthorized("برای ثبت درخواست فروشنده باید وارد حساب کاربری شوید.");

        var limit = await rateLimitService.IsLimitedAsync($"vendor:apply:{userId:N}", 5, 10);
        if (limit.IsLimited)
            return ServiceResult<VendorDto>.RateLimitExceeded("تعداد درخواست‌های ثبت فروشنده بیش از حد مجاز است.");

        if (await repository.OwnerHasVendorAsync(userId, ct))
            return ServiceResult<VendorDto>.Conflict("شما قبلاً یک فروشنده ثبت کرده‌اید؛ می‌توانید درخواست فعلی را پیگیری یا ویرایش کنید.");

        var taxIdentifier = VendorAggregate.NormalizeTaxIdentifier(request.TaxIdentifier);
        if (await repository.TaxIdentifierExistsAsync(taxIdentifier, null, ct))
            return ServiceResult<VendorDto>.Conflict("شناسه مالیاتی قبلاً برای فروشنده دیگری ثبت شده است.");

        VendorAggregate vendor;
        try
        {
            vendor = VendorAggregate.Create(
                request.Name,
                request.LegalName,
                request.TaxIdentifier,
                request.EconomicCode,
                request.Address,
                request.PostalCode,
                request.PhoneNumber,
                request.Email,
                userId,
                dateTimeProvider.UtcNow);
        }
        catch (DomainException ex)
        {
            return ServiceResult<VendorDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        await repository.AddAsync(vendor, ct);
        await unitOfWork.SaveChangesAsync(ct);

        await VendorCommandRules.LogAsync(
            auditService,
            "SubmitVendorApplication",
            vendor,
            userId,
            $"vendor={vendor.Id.Value}; status={vendor.Status}",
            ct);

        return ServiceResult<VendorDto>.Success(VendorMapper.ToDto(vendor, repository.GetRowVersion(vendor)));
    }
}
