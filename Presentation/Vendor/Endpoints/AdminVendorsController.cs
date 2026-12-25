using Application.Vendor.Features.Commands.ApproveVendor;
using Application.Vendor.Features.Commands.RejectVendor;
using Application.Vendor.Features.Commands.SuspendVendor;
using Application.Vendor.Features.Queries.GetAdminVendors;
using Application.Vendor.Features.Queries.GetVendorByIdForMember;
using Application.Vendor.Features.Shared;
using Presentation.Vendor.Requests;

namespace Presentation.Vendor.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/admin/vendors")]
[Authorize(Roles = "Admin")]
[Tags("Admin - Marketplace vendors")]
public sealed class AdminVendorsController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet]
    [SwaggerOperation(OperationId = "AdminVendors_List")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<VendorDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] string? search,
        CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetAdminVendorsQuery(status, search), ct));

    [HttpGet("{id:guid}")]
    [SwaggerOperation(OperationId = "AdminVendors_GetById")]
    [ProducesResponseType(typeof(ApiResponse<VendorDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await Mediator.Send(new GetVendorByIdForMemberQuery(id), ct);
        if (result.IsSuccess)
            VendorHttp.WriteETag(Response, result.Value.RowVersion);

        return ToActionResult(result);
    }

    [HttpPost("{id:guid}/approve")]
    [SwaggerOperation(OperationId = "AdminVendors_Approve")]
    [ProducesResponseType(typeof(ApiResponse<VendorDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Approve(
        Guid id,
        [FromBody] ApproveVendorRequest request,
        [FromHeader(Name = VendorHttp.IfMatchHeader)] string? ifMatch,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new ApproveVendorCommand(id, request.Note, VendorHttp.StripIfMatch(ifMatch)),
                ct));

    [HttpPost("{id:guid}/reject")]
    [SwaggerOperation(OperationId = "AdminVendors_Reject")]
    [ProducesResponseType(typeof(ApiResponse<VendorDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reject(
        Guid id,
        [FromBody] RejectVendorRequest request,
        [FromHeader(Name = VendorHttp.IfMatchHeader)] string? ifMatch,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new RejectVendorCommand(id, request.Reason, VendorHttp.StripIfMatch(ifMatch)),
                ct));

    [HttpPost("{id:guid}/suspend")]
    [SwaggerOperation(OperationId = "AdminVendors_Suspend")]
    [ProducesResponseType(typeof(ApiResponse<VendorDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Suspend(
        Guid id,
        [FromBody] SuspendVendorRequest request,
        [FromHeader(Name = VendorHttp.IfMatchHeader)] string? ifMatch,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new SuspendVendorCommand(id, request.Reason, VendorHttp.StripIfMatch(ifMatch)),
                ct));
}
