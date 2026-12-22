namespace Presentation.ProductQnA.Requests;

public sealed record SubmitQuestionRequest(string Body);

public sealed record AnswerQuestionRequest(string Body);

public sealed class UploadReviewMediaRequest
{
    public IFormFile File { get; init; } = default!;
}
