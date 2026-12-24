using Application.Risk.Features.Shared;

namespace Application.Risk.Contracts;

public interface IOrderRiskService
{
    Task<ServiceResult> AssessOrderAsync(Guid orderId, CancellationToken ct = default);

    Task<bool> IsFulfillmentHeldAsync(Guid orderId, CancellationToken ct = default);

    Task<ServiceResult<RiskModelDto>> TrainShadowModelAsync(CancellationToken ct = default);

    Task<ServiceResult<RiskModelDto>> TrainShadowModelIfDueAsync(CancellationToken ct = default);

    Task<ServiceResult<int>> RetryPendingAsync(CancellationToken ct = default);

    Task<ServiceResult<int>> PurgeExpiredAsync(CancellationToken ct = default);
}
