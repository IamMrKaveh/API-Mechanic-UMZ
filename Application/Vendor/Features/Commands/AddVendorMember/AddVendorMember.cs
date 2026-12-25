using Application.Vendor.Features.Shared;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Domain.Vendor.Interfaces;
using Domain.Vendor.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Vendor.Features.Commands.AddVendorMember;

public sealed record AddVendorMemberCommand(Guid VendorId, Guid UserId, string? RowVersion)
    : ICommand<VendorDto>, IHasUniqueConstraintMapping
{
    public string? MapUniqueConstraintViolation(string? constraintName) =>
        VendorCommandRules.MapMemberConstraint(constraintName);
}

public sealed class AddVendorMemberHandler(
    IVendorRepository repository,
    IUserRepository userRepository,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IAuditService auditService,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<AddVendorMemberCommand, VendorDto>
{
    public async Task<ServiceResult<VendorDto>> Handle(AddVendorMemberCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Marketplace))
            return ServiceResult<VendorDto>.Failure(VendorCommandRules.DisabledMessage);

        if (currentUserService.UserId is not { } actorId || actorId == Guid.Empty)
            return ServiceResult<VendorDto>.Unauthorized();

        var vendor = await repository.GetByIdAsync(VendorId.From(request.VendorId), ct);
        if (vendor is null)
            return ServiceResult<VendorDto>.NotFound("فروشنده یافت نشد.");

        if (!currentUserService.IsAdmin && !vendor.IsOwner(actorId))
        {
            return vendor.IsMember(actorId)
                ? ServiceResult<VendorDto>.Forbidden("فقط مالک فروشنده می‌تواند عضو جدید اضافه کند.")
                : ServiceResult<VendorDto>.NotFound("فروشنده یافت نشد.");
        }

        if (!VendorRowVersion.TryParse(request.RowVersion, out var rowVersion))
            return ServiceResult<VendorDto>.Validation("If-Match نامعتبر است.");

        if (request.UserId == Guid.Empty)
            return ServiceResult<VendorDto>.Validation("شناسه کاربر عضو الزامی است.");

        var targetUser = await userRepository.GetActiveByIdAsync(UserId.From(request.UserId), ct);
        if (targetUser is null)
            return ServiceResult<VendorDto>.NotFound("کاربر موردنظر یافت نشد یا غیرفعال است.");

        try
        {
            vendor.AddMember(request.UserId, dateTimeProvider.UtcNow);
        }
        catch (DomainException ex)
        {
            return ServiceResult<VendorDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        repository.Update(vendor, rowVersion);
        await unitOfWork.SaveChangesAsync(ct);

        await VendorCommandRules.LogAsync(
            auditService,
            "AddVendorMember",
            vendor,
            actorId,
            $"vendor={vendor.Id.Value}; member={request.UserId}",
            ct);

        return ServiceResult<VendorDto>.Success(VendorMapper.ToDto(vendor, repository.GetRowVersion(vendor)));
    }
}
