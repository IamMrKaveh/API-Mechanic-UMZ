using Application.Experiment.Features.Queries.GetActiveAssignments;
using Application.Experiment.Features.Shared;

namespace Presentation.Experiment.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/experiments")]
[AllowAnonymous]
public sealed class ExperimentsController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet("assignments")]
    [SwaggerOperation(OperationId = "Experiments_GetAssignments")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ExperimentAssignmentDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAssignments(
        [FromQuery] bool recordExposure = true,
        CancellationToken ct = default)
        => ToActionResult(await Mediator.Send(new GetActiveAssignmentsQuery(recordExposure), ct));
}
