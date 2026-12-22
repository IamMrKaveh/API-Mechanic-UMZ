using Application.ProductQnA.Features.Commands.ModerateAnswer;
using Application.ProductQnA.Features.Commands.ModerateQuestion;
using Application.ProductQnA.Features.Queries.AdminListProductQuestions;
using Application.ProductQnA.Features.Shared;

namespace Presentation.ProductQnA.Endpoints;

[Route("api/v{version:apiVersion}/admin/product-questions")]
[ApiController]
[Authorize(Roles = "Admin")]
public sealed class AdminProductQuestionsController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PaginatedResult<ProductQuestionDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string status = "Pending",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
        => await Send(new AdminListProductQuestionsQuery(status, page, pageSize), ct);

    [HttpPatch("{questionId:guid}/approve")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Approve(Guid questionId, CancellationToken ct)
        => await Send(new ModerateQuestionCommand(questionId, "Approved"), ct);

    [HttpPatch("{questionId:guid}/reject")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reject(Guid questionId, CancellationToken ct)
        => await Send(new ModerateQuestionCommand(questionId, "Rejected"), ct);

    [HttpPatch("{questionId:guid}/answers/{answerId:guid}/approve")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ApproveAnswer(Guid questionId, Guid answerId, CancellationToken ct)
        => await Send(new ModerateAnswerCommand(questionId, answerId, "Approved"), ct);

    [HttpPatch("{questionId:guid}/answers/{answerId:guid}/reject")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> RejectAnswer(Guid questionId, Guid answerId, CancellationToken ct)
        => await Send(new ModerateAnswerCommand(questionId, answerId, "Rejected"), ct);
}
