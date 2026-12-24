using Application.Audit.Contracts;
using Application.Common.Interfaces;
using Application.Risk.Contracts;
using Application.Risk.Features.Commands;
using Application.Risk.Features.Shared;
using Domain.Risk.Enums;
using Domain.Risk.Interfaces;
using Domain.Risk.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;
using SharedKernel.Exceptions;

namespace Application.Risk.Features.Commands.ReviewOrderRisk;

public sealed record ReviewOrderRiskCommand(Guid AssessmentId, bool Approve, string? Reason)
    : ICommand<OrderRiskAssessmentDto>;

public sealed class ReviewOrderRiskHandler(
    IRiskRepository repository,
    IUnitOfWork unitOfWork,
    IAuditService auditService,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<ReviewOrderRiskCommand, OrderRiskAssessmentDto>
{
    public async Task<ServiceResult<OrderRiskAssessmentDto>> Handle(
        ReviewOrderRiskCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
            return ServiceResult<OrderRiskAssessmentDto>.Failure("قابلیت امتیازدهی ریسک غیرفعال است.");

        var assessment = await repository.GetAssessmentByIdAsync(
            OrderRiskAssessmentId.From(request.AssessmentId),
            ct);
        if (assessment is null)
            return ServiceResult<OrderRiskAssessmentDto>.NotFound("ارزیابی ریسک یافت نشد.");

        if (assessment.Status != OrderRiskStatus.Held)
            return ServiceResult<OrderRiskAssessmentDto>.Failure(
                "فقط ارزیابی در انتظار بازبینی قابل تصمیم‌گیری است.",
                ErrorType.BusinessRule);

        var now = dateTimeProvider.UtcNow;
        var reviewerId = currentUserService.UserId;

        try
        {
            if (request.Approve)
                assessment.Approve(reviewerId, request.Reason, now);
            else
                assessment.Reject(reviewerId, request.Reason ?? string.Empty, now);
        }
        catch (DomainException ex)
        {
            return ServiceResult<OrderRiskAssessmentDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        repository.UpdateAssessment(assessment);
        await unitOfWork.SaveChangesAsync(ct);

        await auditService.LogAsync(
            "Risk",
            request.Approve ? "ApproveOrderRisk" : "RejectOrderRisk",
            IpAddress.Unknown,
            reviewerId is null ? null : Domain.User.ValueObjects.UserId.From(reviewerId.Value),
            entityType: "OrderRiskAssessment",
            entityId: assessment.Id.Value.ToString(),
            details: $"order={assessment.OrderId.Value}; score={assessment.Score}; decision={(request.Approve ? "Approved" : "Rejected")}; reason={assessment.ReviewReason}",
            ct: ct);

        return ServiceResult<OrderRiskAssessmentDto>.Success(RiskMapper.ToDto(assessment));
    }
}
