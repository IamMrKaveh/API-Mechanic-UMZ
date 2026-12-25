using Application.Vendor.Features.Commands.AddVendorMember;
using Application.Vendor.Features.Commands.RemoveVendorMember;
using Application.Vendor.Features.Commands.SubmitVendorApplication;
using Application.Vendor.Features.Commands.UpdateVendorApplication;
using Application.Vendor.Features.Queries.GetMyVendors;
using Application.Vendor.Features.Queries.GetVendorByIdForMember;
using Application.Vendor.Features.Shared;
using Presentation.Vendor.Requests;

namespace Presentation.Vendor.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/vendors")]
[Authorize]
[Tags("Marketplace - Vendors")]
public sealed class VendorsController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet("me")]
    [SwaggerOperation(OperationId = "Vendors_ListMine")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<VendorDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ListMine(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetMyVendorsQuery(), ct));

    [HttpGet("{id:guid}")]
    [SwaggerOperation(OperationId = "Vendors_GetById")]
    [ProducesResponseType(typeof(ApiResponse<VendorDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await Mediator.Send(new GetVendorByIdForMemberQuery(id), ct);
        if (result.IsSuccess)
            VendorHttp.WriteETag(Response, result.Value.RowVersion);

        return ToActionResult(result);
    }

    [HttpPost]
    [SwaggerOperation(OperationId = "Vendors_SubmitApplication")]
    [ProducesResponseType(typeof(ApiResponse<VendorDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> SubmitApplication(
        [FromBody] SubmitVendorApplicationRequest request,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new SubmitVendorApplicationCommand(
                    request.Name,
                    request.LegalName,
                    request.TaxIdentifier,
                    request.EconomicCode,
                    request.Address,
                    request.PostalCode,
                    request.PhoneNumber,
                    request.Email),
                ct),
            StatusCodes.Status201Created);

    [HttpPut("{id:guid}")]
    [SwaggerOperation(OperationId = "Vendors_UpdateApplication")]
    [ProducesResponseType(typeof(ApiResponse<VendorDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateApplication(
        Guid id,
        [FromBody] UpdateVendorApplicationRequest request,
        [FromHeader(Name = VendorHttp.IfMatchHeader)] string? ifMatch,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new UpdateVendorApplicationCommand(
                    id,
                    request.Name,
                    request.LegalName,
                    request.TaxIdentifier,
                    request.EconomicCode,
                    request.Address,
                    request.PostalCode,
                    request.PhoneNumber,
                    request.Email,
                    VendorHttp.StripIfMatch(ifMatch)),
                ct));

    [HttpPost("{id:guid}/members")]
    [SwaggerOperation(OperationId = "Vendors_AddMember")]
    [ProducesResponseType(typeof(ApiResponse<VendorDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddMember(
        Guid id,
        [FromBody] AddVendorMemberRequest request,
        [FromHeader(Name = VendorHttp.IfMatchHeader)] string? ifMatch,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new AddVendorMemberCommand(id, request.UserId, VendorHttp.StripIfMatch(ifMatch)),
                ct));

    [HttpDelete("{id:guid}/members/{userId:guid}")]
    [SwaggerOperation(OperationId = "Vendors_RemoveMember")]
    [ProducesResponseType(typeof(ApiResponse<VendorDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveMember(
        Guid id,
        Guid userId,
        [FromHeader(Name = VendorHttp.IfMatchHeader)] string? ifMatch,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new RemoveVendorMemberCommand(id, userId, VendorHttp.StripIfMatch(ifMatch)),
                ct));
}
