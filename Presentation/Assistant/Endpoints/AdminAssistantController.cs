using Application.Assistant.Features.Commands.CreateKnowledgeArticle;
using Application.Assistant.Features.Commands.DeleteKnowledgeArticle;
using Application.Assistant.Features.Commands.ReindexAssistantKnowledge;
using Application.Assistant.Features.Commands.UpdateKnowledgeArticle;
using Application.Assistant.Features.Queries.GetKnowledgeArticles;
using Application.Assistant.Features.Queries.GetTicketReplySuggestion;
using Application.Assistant.Features.Shared;
using Presentation.Assistant.Requests;

namespace Presentation.Assistant.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/admin/assistant")]
[Authorize(Roles = "Admin")]
[Tags("Admin - Assistant")]
public sealed class AdminAssistantController(IMediator mediator) : BaseApiController(mediator)
{
    [HttpGet("knowledge")]
    [SwaggerOperation(OperationId = "AdminAssistant_ListKnowledge")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<KnowledgeArticleDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListKnowledge(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetKnowledgeArticlesQuery(), ct));

    [HttpPost("knowledge")]
    [SwaggerOperation(OperationId = "AdminAssistant_CreateKnowledge")]
    [ProducesResponseType(typeof(ApiResponse<KnowledgeArticleDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateKnowledge(
        [FromBody] CreateKnowledgeArticleRequest request,
        CancellationToken ct)
        => ToCreatedActionResult(await Mediator.Send(
            new CreateKnowledgeArticleCommand(
                request.Title,
                request.Category,
                request.Content,
                request.IsPublished),
            ct));

    [HttpPut("knowledge/{id:guid}")]
    [SwaggerOperation(OperationId = "AdminAssistant_UpdateKnowledge")]
    [ProducesResponseType(typeof(ApiResponse<KnowledgeArticleDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateKnowledge(
        Guid id,
        [FromBody] UpdateKnowledgeArticleRequest request,
        CancellationToken ct)
        => ToActionResult(await Mediator.Send(
            new UpdateKnowledgeArticleCommand(
                id,
                request.Title,
                request.Category,
                request.Content,
                request.IsPublished),
            ct));

    [HttpDelete("knowledge/{id:guid}")]
    [SwaggerOperation(OperationId = "AdminAssistant_DeleteKnowledge")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteKnowledge(Guid id, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new DeleteKnowledgeArticleCommand(id), ct));

    [HttpPost("knowledge/reindex")]
    [SwaggerOperation(OperationId = "AdminAssistant_ReindexKnowledge")]
    [ProducesResponseType(typeof(ApiResponse<AssistantReindexDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ReindexKnowledge(CancellationToken ct)
        => ToActionResult(await Mediator.Send(new ReindexAssistantKnowledgeCommand(), ct));

    [HttpGet("tickets/{ticketId:guid}/suggestion")]
    [SwaggerOperation(OperationId = "AdminAssistant_GetTicketSuggestion")]
    [ProducesResponseType(typeof(ApiResponse<TicketSuggestionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTicketSuggestion(Guid ticketId, CancellationToken ct)
        => ToActionResult(await Mediator.Send(new GetTicketReplySuggestionQuery(ticketId), ct));
}
