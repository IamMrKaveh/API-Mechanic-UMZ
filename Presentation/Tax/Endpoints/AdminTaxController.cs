using Application.Tax.Features.Commands.AssignProductTaxCategory;
using Application.Tax.Features.Commands.CreateTaxCategory;
using Application.Tax.Features.Commands.CreateTaxRate;
using Application.Tax.Features.Commands.IssueCreditNote;
using Application.Tax.Features.Commands.IssueInvoice;
using Application.Tax.Features.Commands.SubmitInvoice;
using Application.Tax.Features.Commands.UpsertSellerIdentity;
using Application.Tax.Features.Queries.ExportInvoice;
using Application.Tax.Features.Queries.GetInvoices;
using Application.Tax.Features.Queries.GetSellerIdentities;
using Application.Tax.Features.Queries.GetTaxCategories;
using Application.Tax.Features.Queries.GetTaxRates;
using Application.Tax.Features.Shared;

namespace Presentation.Tax.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/admin/tax")]
[Authorize(Roles = "Admin")]
[Tags("Admin - Tax and invoices")]
public sealed class AdminTaxController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet("categories")]
    [SwaggerOperation(OperationId = "AdminTax_ListCategories")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<TaxCategoryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCategories(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetTaxCategoriesQuery(), ct));

    [HttpPost("categories")]
    [SwaggerOperation(OperationId = "AdminTax_CreateCategory")]
    [ProducesResponseType(typeof(ApiResponse<TaxCategoryDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateCategory(
        [FromBody] CreateTaxCategoryRequest request,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(new CreateTaxCategoryCommand(request.Name, request.Description, request.IsDefault), ct),
            StatusCodes.Status201Created);

    [HttpGet("rates")]
    [SwaggerOperation(OperationId = "AdminTax_ListRates")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<TaxRateDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRates([FromQuery] Guid? categoryId, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetTaxRatesQuery(categoryId), ct));

    [HttpPost("rates")]
    [SwaggerOperation(OperationId = "AdminTax_CreateRate")]
    [ProducesResponseType(typeof(ApiResponse<TaxRateDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateRate([FromBody] CreateTaxRateRequest request, CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new CreateTaxRateCommand(
                    request.TaxCategoryId,
                    request.Percentage,
                    request.EffectiveFrom,
                    request.EffectiveTo),
                ct),
            StatusCodes.Status201Created);

    [HttpGet("seller-identities")]
    [SwaggerOperation(OperationId = "AdminTax_ListSellerIdentities")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<SellerIdentityDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSellerIdentities(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetSellerIdentitiesQuery(), ct));

    [HttpPut("seller-identities")]
    [SwaggerOperation(OperationId = "AdminTax_UpsertSellerIdentity")]
    [ProducesResponseType(typeof(ApiResponse<SellerIdentityDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpsertSellerIdentity(
        [FromBody] UpsertSellerIdentityRequest request,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new UpsertSellerIdentityCommand(
                    request.SellerKey,
                    request.LegalName,
                    request.TaxIdentifier,
                    request.EconomicCode,
                    request.Address,
                    request.PostalCode,
                    request.PhoneNumber,
                    request.Email),
                ct));

    [HttpPut("products/{productId:guid}/category")]
    [SwaggerOperation(OperationId = "AdminTax_AssignProductCategory")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AssignProductCategory(
        Guid productId,
        [FromBody] AssignProductTaxCategoryRequest request,
        CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(new AssignProductTaxCategoryCommand(productId, request.TaxCategoryId), ct));

    [HttpGet("invoices")]
    [SwaggerOperation(OperationId = "AdminTax_ListInvoices")]
    [ProducesResponseType(typeof(ApiResponse<PaginatedResult<InvoiceListItemDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInvoices([FromQuery] GetInvoicesRequest request, CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(
                new GetInvoicesQuery(request.Type, request.Status, request.OrderId, request.Page, request.PageSize),
                ct));

    [HttpPost("invoices/issue")]
    [SwaggerOperation(OperationId = "AdminTax_IssueInvoice")]
    [ProducesResponseType(typeof(ApiResponse<InvoiceDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> IssueInvoice([FromBody] IssueInvoiceRequest request, CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(new IssueInvoiceCommand(request.OrderId), ct),
            StatusCodes.Status201Created);

    [HttpPost("invoices/credit-notes")]
    [SwaggerOperation(OperationId = "AdminTax_IssueCreditNote")]
    [ProducesResponseType(typeof(ApiResponse<InvoiceDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> IssueCreditNote([FromBody] IssueCreditNoteRequest request, CancellationToken ct)
        => ToActionResult(
            await Mediator.Send(new IssueCreditNoteCommand(request.OrderId, request.Reason), ct),
            StatusCodes.Status201Created);

    [HttpPost("invoices/{id:guid}/submission")]
    [SwaggerOperation(OperationId = "AdminTax_SubmitInvoice")]
    [ProducesResponseType(typeof(ApiResponse<InvoiceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SubmitInvoice(Guid id, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new SubmitInvoiceCommand(id), ct));

    [HttpGet("invoices/{id:guid}/export")]
    [SwaggerOperation(OperationId = "AdminTax_ExportInvoice")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportInvoice(Guid id, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new ExportInvoiceQuery(id), ct));
}

public sealed record CreateTaxCategoryRequest(string Name, string? Description, bool IsDefault);

public sealed record CreateTaxRateRequest(
    Guid TaxCategoryId,
    decimal Percentage,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo);

public sealed record UpsertSellerIdentityRequest(
    string SellerKey,
    string LegalName,
    string TaxIdentifier,
    string? EconomicCode,
    string Address,
    string PostalCode,
    string PhoneNumber,
    string? Email);

public sealed record AssignProductTaxCategoryRequest(Guid? TaxCategoryId);

public sealed record GetInvoicesRequest(
    string? Type,
    string? Status,
    Guid? OrderId,
    int Page = 1,
    int PageSize = 20);

public sealed record IssueInvoiceRequest(Guid OrderId);

public sealed record IssueCreditNoteRequest(Guid OrderId, string Reason);
