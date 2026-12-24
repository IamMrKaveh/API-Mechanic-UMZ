using Application.Risk.Contracts;
using Application.Risk.Features.Shared;

namespace Application.Risk.Features.Commands.TrainRiskModel;

public sealed record TrainRiskModelCommand : ICommand<RiskModelDto>;

public sealed class TrainRiskModelHandler(IOrderRiskService riskService)
    : ICommandHandler<TrainRiskModelCommand, RiskModelDto>
{
    public Task<ServiceResult<RiskModelDto>> Handle(TrainRiskModelCommand request, CancellationToken ct)
        => riskService.TrainShadowModelAsync(ct);
}
