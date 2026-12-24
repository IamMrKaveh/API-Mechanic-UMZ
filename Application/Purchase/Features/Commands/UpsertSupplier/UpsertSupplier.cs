using Application.Purchase.Features.Shared;
using Domain.Purchase.Aggregates;
using Domain.Purchase.Interfaces;
using Domain.Purchase.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Purchase.Features.Commands.UpsertSupplier;

public sealed record UpsertSupplierCommand(
    Guid? Id,
    string Name,
    string? ContactName,
    string? PhoneNumber,
    string? Email,
    int? LeadTimeDays) : ICommand<SupplierDto>;

public sealed class UpsertSupplierHandler(
    IPurchaseRepository repository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<UpsertSupplierCommand, SupplierDto>
{
    public async Task<ServiceResult<SupplierDto>> Handle(UpsertSupplierCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.PurchasePlanning))
            return ServiceResult<SupplierDto>.Failure("قابلیت برنامه‌ریزی خرید غیرفعال است.");

        var now = dateTimeProvider.UtcNow;
        Supplier supplier;

        if (request.Id.HasValue)
        {
            var existing = await repository.GetSupplierByIdAsync(SupplierId.From(request.Id.Value), ct);
            if (existing is null)
                return ServiceResult<SupplierDto>.NotFound("تأمین‌کننده یافت نشد.");

            try
            {
                existing.Update(
                    request.Name,
                    request.ContactName,
                    request.PhoneNumber,
                    request.Email,
                    request.LeadTimeDays,
                    now);
            }
            catch (DomainException ex)
            {
                return ServiceResult<SupplierDto>.Failure(ex.Message, ErrorType.BusinessRule);
            }

            repository.UpdateSupplier(existing);
            supplier = existing;
        }
        else
        {
            try
            {
                supplier = Supplier.Create(
                    request.Name,
                    request.ContactName,
                    request.PhoneNumber,
                    request.Email,
                    request.LeadTimeDays,
                    now);
            }
            catch (DomainException ex)
            {
                return ServiceResult<SupplierDto>.Failure(ex.Message, ErrorType.BusinessRule);
            }

            await repository.AddSupplierAsync(supplier, ct);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<SupplierDto>.Success(PurchaseMapper.ToDto(supplier));
    }
}
