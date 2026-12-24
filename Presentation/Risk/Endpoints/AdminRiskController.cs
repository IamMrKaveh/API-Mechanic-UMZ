using Application.Risk.Features.Commands.PromoteRiskModel;
using Application.Risk.Features.Commands.ReviewOrderRisk;
using Application.Risk.Features.Commands.TrainRiskModel;
using Application.Risk.Features.Commands.UpdateRiskSettings;
using Application.Risk.Features.Queries.GetRiskAssessmentById;
using Application.Risk.Features.Queries.GetRiskAssessments;
using Application.Risk.Features.Queries.GetRiskModels;
using Application.Risk.Features.Queries.GetRiskSettings;
using Application.Risk.Features.Shared;

namespace Presentation.Risk.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/admin/risk")]
[Authorize(Roles = "Admin")]
[Tags("Admin - Order risk")]
public sealed class AdminRiskController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet("assessments")]
    [SwaggerOperation(OperationId = "AdminRisk_ListAssessments")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<OrderRiskAssessmentDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAssessments([FromQuery] string? status, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetRiskAssessmentsQuery(status), ct));

    [HttpGet("assessments/{id:guid}")]
    [SwaggerOperation(OperationId = "AdminRisk_GetAssessment")]
    [ProducesResponseType(typeof(ApiResponse<OrderRiskAssessmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAssessment(Guid id, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetRiskAssessmentByIdQuery(id), ct));

    [HttpPost("assessments/{id:guid}/review")]
    [SwaggerOperation(OperationId = "AdminRisk_ReviewAssessment")]
    [ProducesResponseType(typeof(ApiResponse<OrderRiskAssessmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ReviewAssessment(
        Guid id,
        [FromBody] ReviewOrderRiskRequest request,
        CancellationToken ct)
        => ToActionResult(await Mediator.Send(
            new ReviewOrderRiskCommand(id, request.Approve, request.Reason),
            ct));

    [HttpGet("settings")]
    [SwaggerOperation(OperationId = "AdminRisk_GetSettings")]
    [ProducesResponseType(typeof(ApiResponse<RiskSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettings(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetRiskSettingsQuery(), ct));

    [HttpPut("settings")]
    [SwaggerOperation(OperationId = "AdminRisk_UpdateSettings")]
    [ProducesResponseType(typeof(ApiResponse<RiskSettingsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateSettings(
        [FromBody] UpdateRiskSettingsRequest request,
        CancellationToken ct)
        => ToActionResult(await Mediator.Send(
            new UpdateRiskSettingsCommand(
                request.HoldThreshold,
                request.MinimumLabelledOutcomes,
                request.RetentionDays,
                request.ModelOperative),
            ct));

    [HttpGet("models")]
    [SwaggerOperation(OperationId = "AdminRisk_ListModels")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<RiskModelDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListModels(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetRiskModelsQuery(), ct));

    [HttpPost("models/train")]
    [SwaggerOperation(OperationId = "AdminRisk_TrainModel")]
    [ProducesResponseType(typeof(ApiResponse<RiskModelDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> TrainModel(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new TrainRiskModelCommand(), ct));

    [HttpPost("models/{id:guid}/promote")]
    [SwaggerOperation(OperationId = "AdminRisk_PromoteModel")]
    [ProducesResponseType(typeof(ApiResponse<RiskModelDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PromoteModel(Guid id, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new PromoteRiskModelCommand(id), ct));
}

public sealed record ReviewOrderRiskRequest(bool Approve, string? Reason);

public sealed record UpdateRiskSettingsRequest(
    int HoldThreshold,
    int MinimumLabelledOutcomes,
    int RetentionDays,
    bool ModelOperative);
