using Application.Audit.Contracts;
using Application.Vendor.Features.Shared;
using Domain.Vendor.Interfaces;
using VendorAggregate = Domain.Vendor.Aggregates.Vendor;
using Domain.Vendor.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Vendor.Features.Commands.UpdateVendorApplication;

public sealed record UpdateVendorApplicationCommand(
    Guid Id,
    string Name,
    string LegalName,
    string TaxIdentifier,
    string? EconomicCode,
    string Address,
    string PostalCode,
    string PhoneNumber,
    string? Email,
    string? RowVersion) : ICommand<VendorDto>, IHasUniqueConstraintMapping
{
    public string? MapUniqueConstraintViolation(string? constraintName) =>
        VendorCommandRules.MapTaxIdentifierConstraint(constraintName);
}

public sealed class UpdateVendorApplicationHandler(
    IVendorRepository repository,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IAuditService auditService,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<UpdateVendorApplicationCommand, VendorDto>
{
    public async Task<ServiceResult<VendorDto>> Handle(
        UpdateVendorApplicationCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Marketplace))
            return ServiceResult<VendorDto>.Failure(VendorCommandRules.DisabledMessage);

        if (currentUserService.UserId is not { } userId || userId == Guid.Empty)
            return ServiceResult<VendorDto>.Unauthorized();

        var vendor = await repository.GetByIdAsync(VendorId.From(request.Id), ct);
        if (vendor is null)
            return ServiceResult<VendorDto>.NotFound("فروشنده یافت نشد.");

        if (!vendor.IsOwner(userId))
        {
            return vendor.IsMember(userId)
                ? ServiceResult<VendorDto>.Forbidden("فقط مالک فروشنده می‌تواند مشخصات درخواست را ویرایش کند.")
                : ServiceResult<VendorDto>.NotFound("فروشنده یافت نشد.");
        }

        if (!VendorRowVersion.TryParse(request.RowVersion, out var rowVersion))
            return ServiceResult<VendorDto>.Validation("If-Match نامعتبر است.");

        var taxIdentifier = VendorAggregate.NormalizeTaxIdentifier(request.TaxIdentifier);
        if (await repository.TaxIdentifierExistsAsync(taxIdentifier, vendor.Id, ct))
            return ServiceResult<VendorDto>.Conflict("شناسه مالیاتی قبلاً برای فروشنده دیگری ثبت شده است.");

        try
        {
            vendor.UpdateProfile(
                request.Name,
                request.LegalName,
                request.TaxIdentifier,
                request.EconomicCode,
                request.Address,
                request.PostalCode,
                request.PhoneNumber,
                request.Email,
                dateTimeProvider.UtcNow);
        }
        catch (DomainException ex)
        {
            return ServiceResult<VendorDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        repository.Update(vendor, rowVersion);
        await unitOfWork.SaveChangesAsync(ct);

        await VendorCommandRules.LogAsync(
            auditService,
            "UpdateVendorApplication",
            vendor,
            userId,
            $"vendor={vendor.Id.Value}; status={vendor.Status}",
            ct);

        return ServiceResult<VendorDto>.Success(VendorMapper.ToDto(vendor, repository.GetRowVersion(vendor)));
    }
}
