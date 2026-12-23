using Application.Tax.Features.Queries.GetInvoiceById;
using Application.Tax.Features.Queries.GetOrderInvoices;
using Application.Tax.Features.Shared;

namespace Presentation.Tax.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/invoices")]
[Authorize]
[Tags("Invoices")]
public sealed class InvoicesController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet("{id:guid}")]
    [SwaggerOperation(OperationId = "Invoices_GetById")]
    [ProducesResponseType(typeof(ApiResponse<InvoiceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetInvoiceByIdQuery(id), ct));

    [HttpGet("orders/{orderId:guid}")]
    [SwaggerOperation(OperationId = "Invoices_ListForOrder")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<InvoiceDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListForOrder(Guid orderId, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetOrderInvoicesQuery(orderId), ct));
}
