using Application.Campaign.Features.Commands.ChangeCampaignStatus;
using Application.Campaign.Features.Commands.CreateCampaign;
using Application.Campaign.Features.Queries.GetCampaigns;
using Application.Campaign.Features.Shared;

namespace Presentation.Campaign.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/admin/campaigns")]
[Authorize(Roles = "Admin")]
public sealed class AdminCampaignsController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet]
    [SwaggerOperation(OperationId = "AdminCampaigns_List")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<CampaignDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetCampaignsQuery(), ct));

    [HttpPost]
    [SwaggerOperation(OperationId = "AdminCampaigns_Create")]
    [ProducesResponseType(typeof(ApiResponse<CampaignDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateCampaignRequest request, CancellationToken ct)
    {
        var command = new CreateCampaignCommand(
            request.Name,
            request.Description,
            request.StartAt,
            request.EndAt,
            request.Priority,
            request.DiscountType,
            request.DiscountValue,
            request.PerUserLimit,
            request.AllowDiscountCodes,
            request.Targets.Select(t => new CampaignTargetInput(t.TargetType, t.TargetId)).ToList(),
            request.Quotas.Select(q => new CampaignQuotaInput(q.VariantId, q.Quota)).ToList());

        return ToActionResult(await Mediator.Send(command, ct), StatusCodes.Status201Created);
    }

    [HttpPost("{id:guid}/status")]
    [SwaggerOperation(OperationId = "AdminCampaigns_ChangeStatus")]
    [ProducesResponseType(typeof(ApiResponse<CampaignDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangeStatus(
        Guid id,
        [FromBody] ChangeCampaignStatusRequest request,
        CancellationToken ct)
        => ToActionResult(await Mediator.Send(new ChangeCampaignStatusCommand(id, request.Action), ct));
}

public sealed record CampaignTargetRequest(string TargetType, Guid TargetId);

public sealed record CampaignQuotaRequest(Guid VariantId, int Quota);

public sealed record CreateCampaignRequest(
    string Name,
    string? Description,
    DateTime StartAt,
    DateTime EndAt,
    int Priority,
    string DiscountType,
    decimal DiscountValue,
    int? PerUserLimit,
    bool AllowDiscountCodes,
    IReadOnlyList<CampaignTargetRequest> Targets,
    IReadOnlyList<CampaignQuotaRequest> Quotas);

public sealed record ChangeCampaignStatusRequest(string Action);
