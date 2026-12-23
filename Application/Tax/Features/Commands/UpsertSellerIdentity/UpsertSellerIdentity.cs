using Application.Tax.Features.Commands;
using Application.Tax.Features.Shared;
using Domain.Tax.Aggregates;
using Domain.Tax.Interfaces;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Tax.Features.Commands.UpsertSellerIdentity;

public sealed record UpsertSellerIdentityCommand(
    string SellerKey,
    string LegalName,
    string TaxIdentifier,
    string? EconomicCode,
    string Address,
    string PostalCode,
    string PhoneNumber,
    string? Email) : ICommand<SellerIdentityDto>;

public sealed class UpsertSellerIdentityHandler(
    ITaxRepository taxRepository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<UpsertSellerIdentityCommand, SellerIdentityDto>
{
    public async Task<ServiceResult<SellerIdentityDto>> Handle(
        UpsertSellerIdentityCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return ServiceResult<SellerIdentityDto>.Failure("قابلیت مالیات و فاکتور رسمی غیرفعال است.");

        var existing = await taxRepository.GetSellerIdentityAsync(request.SellerKey, ct);
        var now = dateTimeProvider.UtcNow;

        if (existing is null)
        {
            SellerIdentity created;
            try
            {
                created = SellerIdentity.Create(
                    request.SellerKey,
                    request.LegalName,
                    request.TaxIdentifier,
                    request.EconomicCode,
                    request.Address,
                    request.PostalCode,
                    request.PhoneNumber,
                    request.Email,
                    now);
            }
            catch (DomainException ex)
            {
                return ServiceResult<SellerIdentityDto>.Failure(ex.Message, ErrorType.BusinessRule);
            }

            await taxRepository.AddSellerIdentityAsync(created, ct);
            await unitOfWork.SaveChangesAsync(ct);

            return ServiceResult<SellerIdentityDto>.Success(TaxMapper.ToDto(created));
        }

        try
        {
            existing.Update(
                request.LegalName,
                request.TaxIdentifier,
                request.EconomicCode,
                request.Address,
                request.PostalCode,
                request.PhoneNumber,
                request.Email,
                now);
        }
        catch (DomainException ex)
        {
            return ServiceResult<SellerIdentityDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        taxRepository.UpdateSellerIdentity(existing);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<SellerIdentityDto>.Success(TaxMapper.ToDto(existing));
    }
}
