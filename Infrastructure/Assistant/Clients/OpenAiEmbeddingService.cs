using Application.Assistant.Contracts;
using Application.Assistant.Options;

namespace Infrastructure.Assistant.Clients;

public sealed class OpenAiEmbeddingService(
    HttpClient httpClient,
    IOptions<AssistantOptions> options) : IEmbeddingService
{
    private readonly AssistantOptions _options = options.Value;

    public async Task<float[]?> EmbedAsync(string text, CancellationToken ct = default)
    {
        if (!_options.IsProviderConfigured || string.IsNullOrWhiteSpace(text))
            return null;

        try
        {
            var baseUrl = _options.BaseUrl.TrimEnd('/');
            using var request = new HttpRequestMessage(System.Net.Http.HttpMethod.Post, $"{baseUrl}/embeddings");
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Bearer",
                _options.ApiKey);
            request.Content = new StringContent(
                JsonSerializer.Serialize(new
                {
                    model = _options.EmbeddingModel,
                    input = text
                }),
                Encoding.UTF8,
                "application/json");

            using var response = await httpClient.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                return null;

            var json = await response.Content.ReadAsStringAsync(ct);
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("data", out var data)
                || data.ValueKind != JsonValueKind.Array
                || data.GetArrayLength() == 0)
            {
                return null;
            }

            if (!data[0].TryGetProperty("embedding", out var embedding)
                || embedding.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var vector = new float[embedding.GetArrayLength()];
            var index = 0;
            foreach (var value in embedding.EnumerateArray())
                vector[index++] = value.GetSingle();

            return vector;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }
}
