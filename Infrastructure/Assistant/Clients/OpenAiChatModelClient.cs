using Application.Assistant.Contracts;
using Application.Assistant.Options;

namespace Infrastructure.Assistant.Clients;

public sealed class OpenAiChatModelClient(
    HttpClient httpClient,
    IOptions<AssistantOptions> options) : IChatModelClient
{
    private readonly AssistantOptions _options = options.Value;

    public async IAsyncEnumerable<string> StreamAsync(
        ChatCompletionRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        EnsureConfigured();

        var payload = new
        {
            model = _options.ChatModel,
            messages = request.Messages.Select(m => new { role = m.Role, content = m.Content }).ToArray(),
            max_tokens = request.MaxTokens,
            temperature = request.Temperature,
            stream = true
        };

        using var message = CreateRequest("chat/completions", payload);
        using var response = await httpClient.SendAsync(
            message,
            HttpCompletionOption.ResponseHeadersRead,
            ct);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException(
                $"Chat provider returned {(int)response.StatusCode}: {Truncate(error, 300)}");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);

        while (true)
        {
            var line = await reader.ReadLineAsync(ct);
            if (line is null)
                yield break;

            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith(':'))
                continue;

            if (!trimmed.StartsWith("data:", StringComparison.Ordinal))
                continue;

            var data = trimmed[5..].Trim();
            if (data == "[DONE]")
                yield break;

            string? delta = null;
            try
            {
                using var document = JsonDocument.Parse(data);
                delta = ExtractStreamDelta(document.RootElement);
            }
            catch (JsonException)
            {
                delta = null;
            }

            if (!string.IsNullOrEmpty(delta))
                yield return delta;
        }
    }

    public async Task<string> CompleteAsync(ChatCompletionRequest request, CancellationToken ct)
    {
        EnsureConfigured();

        var payload = new
        {
            model = _options.ChatModel,
            messages = request.Messages.Select(m => new { role = m.Role, content = m.Content }).ToArray(),
            max_tokens = request.MaxTokens,
            temperature = request.Temperature,
            stream = false
        };

        using var message = CreateRequest("chat/completions", payload);
        using var response = await httpClient.SendAsync(message, ct);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException(
                $"Chat provider returned {(int)response.StatusCode}: {Truncate(error, 300)}");
        }

        var json = await response.Content.ReadAsStringAsync(ct);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("choices", out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0)
        {
            return string.Empty;
        }

        var first = choices[0];
        if (!first.TryGetProperty("message", out var messageElement)
            || !messageElement.TryGetProperty("content", out var content)
            || content.ValueKind != JsonValueKind.String)
        {
            return string.Empty;
        }

        return content.GetString()?.Trim() ?? string.Empty;
    }

    private HttpRequestMessage CreateRequest(string path, object payload)
    {
        var baseUrl = _options.BaseUrl.TrimEnd('/');
        var request = new HttpRequestMessage(System.Net.Http.HttpMethod.Post, $"{baseUrl}/{path}");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer",
            _options.ApiKey);
        request.Content = new StringContent(
            JsonSerializer.Serialize(payload),
            Encoding.UTF8,
            "application/json");
        return request;
    }

    private void EnsureConfigured()
    {
        if (!_options.IsProviderConfigured)
            throw new InvalidOperationException("سرویس هوش مصنوعی پیکربندی نشده است.");
    }

    private static string? ExtractStreamDelta(JsonElement root)
    {
        if (!root.TryGetProperty("choices", out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0)
        {
            return null;
        }

        var first = choices[0];
        if (!first.TryGetProperty("delta", out var delta)
            || !delta.TryGetProperty("content", out var content)
            || content.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return content.GetString();
    }

    private static string Truncate(string value, int max)
        => value.Length <= max ? value : value[..max];
}
