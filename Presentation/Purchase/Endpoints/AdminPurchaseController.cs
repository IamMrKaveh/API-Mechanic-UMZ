using Application.Purchase.Features.Commands.AssignVariantSupplier;
using Application.Purchase.Features.Commands.CancelPurchaseOrder;
using Application.Purchase.Features.Commands.CreatePurchaseOrder;
using Application.Purchase.Features.Commands.ReceivePurchaseOrder;
using Application.Purchase.Features.Commands.UpdatePurchaseOrderLines;
using Application.Purchase.Features.Commands.UpsertSupplier;
using Application.Purchase.Features.Queries.GetPurchaseOrderById;
using Application.Purchase.Features.Queries.GetPurchaseOrders;
using Application.Purchase.Features.Queries.GetPurchaseSuggestions;
using Application.Purchase.Features.Queries.GetSuppliers;
using Application.Purchase.Features.Shared;

namespace Presentation.Purchase.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/admin/purchase")]
[Authorize(Roles = "Admin")]
[Tags("Admin - Purchase planning")]
public sealed class AdminPurchaseController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet("suppliers")]
    [SwaggerOperation(OperationId = "AdminPurchase_ListSuppliers")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<SupplierDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSuppliers(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetSuppliersQuery(), ct));

    [HttpPost("suppliers")]
    [SwaggerOperation(OperationId = "AdminPurchase_CreateSupplier")]
    [ProducesResponseType(typeof(ApiResponse<SupplierDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateSupplier([FromBody] UpsertSupplierRequest request, CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new UpsertSupplierCommand(
                    null,
                    request.Name,
                    request.ContactName,
                    request.PhoneNumber,
                    request.Email,
                    request.LeadTimeDays),
                ct),
            StatusCodes.Status201Created);

    [HttpPut("suppliers/{id:guid}")]
    [SwaggerOperation(OperationId = "AdminPurchase_UpdateSupplier")]
    [ProducesResponseType(typeof(ApiResponse<SupplierDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateSupplier(
        Guid id,
        [FromBody] UpsertSupplierRequest request,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new UpsertSupplierCommand(
                    id,
                    request.Name,
                    request.ContactName,
                    request.PhoneNumber,
                    request.Email,
                    request.LeadTimeDays),
                ct));

    [HttpPut("variants/{variantId:guid}/supplier")]
    [SwaggerOperation(OperationId = "AdminPurchase_AssignVariantSupplier")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AssignVariantSupplier(
        Guid variantId,
        [FromBody] AssignVariantSupplierRequest request,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(new AssignVariantSupplierCommand(variantId, request.SupplierId), ct));

    [HttpGet("suggestions")]
    [SwaggerOperation(OperationId = "AdminPurchase_ListSuggestions")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<PurchaseSuggestionDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSuggestions(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetPurchaseSuggestionsQuery(), ct));

    [HttpGet("orders")]
    [SwaggerOperation(OperationId = "AdminPurchase_ListOrders")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<PurchaseOrderDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOrders(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetPurchaseOrdersQuery(), ct));

    [HttpGet("orders/{id:guid}")]
    [SwaggerOperation(OperationId = "AdminPurchase_GetOrder")]
    [ProducesResponseType(typeof(ApiResponse<PurchaseOrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOrder(Guid id, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetPurchaseOrderByIdQuery(id), ct));

    [HttpPost("orders")]
    [SwaggerOperation(OperationId = "AdminPurchase_CreateOrder")]
    [ProducesResponseType(typeof(ApiResponse<PurchaseOrderDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateOrder([FromBody] CreatePurchaseOrderRequest request, CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new CreatePurchaseOrderCommand(
                    request.SupplierId,
                    request.WarehouseId,
                    request.Note,
                    request.Lines.Select(l => new PurchaseOrderLineInput(l.VariantId, l.Quantity)).ToList()),
                ct),
            StatusCodes.Status201Created);

    [HttpPut("orders/{id:guid}/lines")]
    [SwaggerOperation(OperationId = "AdminPurchase_UpdateOrderLines")]
    [ProducesResponseType(typeof(ApiResponse<PurchaseOrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateOrderLines(
        Guid id,
        [FromBody] UpdatePurchaseOrderLinesRequest request,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new UpdatePurchaseOrderLinesCommand(
                    id,
                    request.Lines.Select(l => new PurchaseOrderLineInput(l.VariantId, l.Quantity)).ToList()),
                ct));

    [HttpPost("orders/{id:guid}/receive")]
    [SwaggerOperation(OperationId = "AdminPurchase_ReceiveOrder")]
    [ProducesResponseType(typeof(ApiResponse<PurchaseOrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ReceiveOrder(
        Guid id,
        [FromBody] ReceivePurchaseOrderRequest request,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(new ReceivePurchaseOrderCommand(id, request.WarehouseId), ct));

    [HttpPost("orders/{id:guid}/cancel")]
    [SwaggerOperation(OperationId = "AdminPurchase_CancelOrder")]
    [ProducesResponseType(typeof(ApiResponse<PurchaseOrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CancelOrder(Guid id, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new CancelPurchaseOrderCommand(id), ct));
}

public sealed record UpsertSupplierRequest(
    string Name,
    string? ContactName,
    string? PhoneNumber,
    string? Email,
    int? LeadTimeDays);

public sealed record AssignVariantSupplierRequest(Guid SupplierId);

public sealed record PurchaseOrderLineRequest(Guid VariantId, int Quantity);

public sealed record CreatePurchaseOrderRequest(
    Guid SupplierId,
    Guid? WarehouseId,
    string? Note,
    IReadOnlyList<PurchaseOrderLineRequest> Lines);

public sealed record UpdatePurchaseOrderLinesRequest(IReadOnlyList<PurchaseOrderLineRequest> Lines);

public sealed record ReceivePurchaseOrderRequest(Guid? WarehouseId);
