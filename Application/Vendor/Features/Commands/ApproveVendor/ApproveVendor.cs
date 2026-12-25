using Application.Vendor.Features.Shared;
using Domain.Vendor.Interfaces;
using Domain.Vendor.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Vendor.Features.Commands.ApproveVendor;

public sealed record ApproveVendorCommand(Guid Id, string? Note, string? RowVersion) : ICommand<VendorDto>;

public sealed class ApproveVendorHandler(
    IVendorRepository repository,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IAuditService auditService,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<ApproveVendorCommand, VendorDto>
{
    public async Task<ServiceResult<VendorDto>> Handle(ApproveVendorCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Marketplace))
            return ServiceResult<VendorDto>.Failure(VendorCommandRules.DisabledMessage);

        if (!currentUserService.IsAdmin || currentUserService.UserId is not { } adminId || adminId == Guid.Empty)
            return ServiceResult<VendorDto>.Forbidden("فقط مدیر می‌تواند درخواست فروشنده را تأیید کند.");

        var vendor = await repository.GetByIdAsync(VendorId.From(request.Id), ct);
        if (vendor is null)
            return ServiceResult<VendorDto>.NotFound("فروشنده یافت نشد.");

        if (!VendorRowVersion.TryParse(request.RowVersion, out var rowVersion))
            return ServiceResult<VendorDto>.Validation("If-Match نامعتبر است.");

        try
        {
            vendor.Approve(adminId, request.Note, dateTimeProvider.UtcNow);
        }
        catch (DomainException ex)
        {
            return ServiceResult<VendorDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        repository.Update(vendor, rowVersion);
        await unitOfWork.SaveChangesAsync(ct);

        await VendorCommandRules.LogAsync(
            auditService,
            "ApproveVendor",
            vendor,
            adminId,
            $"vendor={vendor.Id.Value}; status={vendor.Status}",
            ct);

        return ServiceResult<VendorDto>.Success(VendorMapper.ToDto(vendor, repository.GetRowVersion(vendor)));
    }
}
