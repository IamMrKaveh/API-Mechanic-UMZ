using Application.Assistant.Contracts;
using Application.Assistant.Features.Commands.HandoffConversation;
using Application.Assistant.Features.Commands.StartAssistantChat;
using Application.Assistant.Features.Shared;
using Presentation.Assistant.Requests;

namespace Presentation.Assistant.Endpoints;

[ApiController]
[Route("api/v{version:apiVersion}/assistant")]
[Authorize]
[Tags("Assistant")]
public sealed class AssistantController(
    IMediator mediator,
    IAssistantChatService chatService) : BaseApiController(mediator)
{
    private static readonly JsonSerializerOptions StreamJsonOptions = new(JsonSerializerDefaults.Web);

    [HttpPost("chat/stream")]
    [SwaggerOperation(OperationId = "Assistant_ChatStream")]
    [Produces("text/event-stream")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ChatStream(
        [FromBody] StartAssistantChatRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(
            new StartAssistantChatCommand(request.ConversationId, request.Message),
            ct);

        if (result.IsFailure)
            return ToActionResult(result);

        Response.StatusCode = StatusCodes.Status200OK;
        Response.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";

        try
        {
            await foreach (var streamEvent in chatService.StreamAsync(result.Value, ct))
            {
                var data = JsonSerializer.Serialize(streamEvent.Data, StreamJsonOptions);
                await Response.WriteAsync($"event: {streamEvent.Type}\ndata: {data}\n\n", ct);
                await Response.Body.FlushAsync(ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return new EmptyResult();
        }

        return new EmptyResult();
    }

    [HttpPost("conversations/{id:guid}/handoff")]
    [SwaggerOperation(OperationId = "Assistant_HandoffConversation")]
    [ProducesResponseType(typeof(ApiResponse<AssistantHandoffDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> HandoffConversation(
        Guid id,
        [FromBody] HandoffConversationRequest request,
        CancellationToken ct)
        => ToActionResult(await Mediator.Send(
            new HandoffConversationCommand(id, request.Consent, request.Subject),
            ct));
}
