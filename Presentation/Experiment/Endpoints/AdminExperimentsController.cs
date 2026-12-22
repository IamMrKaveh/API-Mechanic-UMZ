using Application.Experiment.Features.Commands.ChangeExperimentStatus;
using Application.Experiment.Features.Commands.CreateExperiment;
using Application.Experiment.Features.Commands.UpdateExperiment;
using Application.Experiment.Features.Queries.GetExperimentById;
using Application.Experiment.Features.Queries.GetExperimentResults;
using Application.Experiment.Features.Queries.GetExperiments;
using Application.Experiment.Features.Shared;

namespace Presentation.Experiment.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/admin/experiments")]
[Authorize(Roles = "Admin")]
public sealed class AdminExperimentsController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet]
    [SwaggerOperation(OperationId = "AdminExperiments_List")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ExperimentDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetExperimentsQuery(), ct));

    [HttpGet("{id:guid}")]
    [SwaggerOperation(OperationId = "AdminExperiments_GetById")]
    [ProducesResponseType(typeof(ApiResponse<ExperimentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetExperimentByIdQuery(id), ct));

    [HttpGet("{id:guid}/results")]
    [SwaggerOperation(OperationId = "AdminExperiments_GetResults")]
    [ProducesResponseType(typeof(ApiResponse<ExperimentResultsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetResults(Guid id, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetExperimentResultsQuery(id), ct));

    [HttpPost]
    [SwaggerOperation(OperationId = "AdminExperiments_Create")]
    [ProducesResponseType(typeof(ApiResponse<ExperimentDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateExperimentRequest request, CancellationToken ct)
    {
        var command = new CreateExperimentCommand(
            request.Key,
            request.Name,
            request.Description,
            request.Variants.Select(v => new ExperimentVariantInput(v.Key, v.Weight)).ToList(),
            request.TrafficAllocation,
            request.PrimaryMetric,
            request.StartAt,
            request.EndAt);

        var result = await Mediator.Send(command, ct);
        return ToActionResult(result, StatusCodes.Status201Created);
    }

    [HttpPut("{id:guid}")]
    [SwaggerOperation(OperationId = "AdminExperiments_Update")]
    [ProducesResponseType(typeof(ApiResponse<ExperimentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateExperimentRequest request,
        CancellationToken ct)
    {
        var command = new UpdateExperimentCommand(
            id,
            request.Name,
            request.Description,
            request.Variants.Select(v => new ExperimentVariantInput(v.Key, v.Weight)).ToList(),
            request.TrafficAllocation,
            request.PrimaryMetric,
            request.StartAt,
            request.EndAt);

        return ToActionResult(await Mediator.Send(command, ct));
    }

    [HttpPost("{id:guid}/status")]
    [SwaggerOperation(OperationId = "AdminExperiments_ChangeStatus")]
    [ProducesResponseType(typeof(ApiResponse<ExperimentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangeStatus(
        Guid id,
        [FromBody] ChangeExperimentStatusRequest request,
        CancellationToken ct)
        => ToActionResult(await Mediator.Send(new ChangeExperimentStatusCommand(id, request.Action), ct));
}

public sealed record ExperimentVariantRequest(string Key, int Weight);

public sealed record CreateExperimentRequest(
    string Key,
    string Name,
    string? Description,
    IReadOnlyList<ExperimentVariantRequest> Variants,
    int TrafficAllocation,
    string PrimaryMetric,
    DateTime? StartAt,
    DateTime? EndAt);

public sealed record UpdateExperimentRequest(
    string Name,
    string? Description,
    IReadOnlyList<ExperimentVariantRequest> Variants,
    int TrafficAllocation,
    string PrimaryMetric,
    DateTime? StartAt,
    DateTime? EndAt);

public sealed record ChangeExperimentStatusRequest(string Action);
