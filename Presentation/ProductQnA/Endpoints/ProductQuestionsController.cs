using Application.ProductQnA.Features.Commands.AnswerQuestion;
using Application.ProductQnA.Features.Commands.SubmitProductQuestion;
using Application.ProductQnA.Features.Queries.ListProductQuestions;
using Application.ProductQnA.Features.Shared;
using Presentation.ProductQnA.Requests;

namespace Presentation.ProductQnA.Endpoints;

[Route("api/v{version:apiVersion}/products/{productId:guid}/questions")]
[ApiController]
public sealed class ProductQuestionsController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<PaginatedResult<ProductQuestionDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        Guid productId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
        => await Send(new ListProductQuestionsQuery(productId, page, pageSize), ct);

    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<ProductQuestionDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Submit(
        Guid productId,
        [FromBody] SubmitQuestionRequest request,
        CancellationToken ct)
        => await SendCreated(new SubmitProductQuestionCommand(productId, request.Body), ct);

    [HttpPost("{questionId:guid}/answers")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<ProductAnswerDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Answer(
        Guid productId,
        Guid questionId,
        [FromBody] AnswerQuestionRequest request,
        CancellationToken ct)
        => await SendCreated(new AnswerQuestionCommand(questionId, request.Body), ct);
}
