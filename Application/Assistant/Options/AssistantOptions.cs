namespace Application.Assistant.Options;

public sealed class AssistantOptions
{
    public const string SectionName = "AiAssistant";

    public string BaseUrl { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public string ChatModel { get; set; } = "gpt-4o-mini";

    public string EmbeddingModel { get; set; } = "text-embedding-3-small";

    public int TimeoutSeconds { get; set; } = 30;

    public int MaxOutputTokens { get; set; } = 600;

    public int DailyTokenBudget { get; set; } = 200_000;

    public int RequestsPerMinute { get; set; } = 10;

    public int MaxMessageLength { get; set; } = 2_000;

    public int MaxHistoryMessages { get; set; } = 8;

    public int RetrievalLimit { get; set; } = 5;

    public int RetentionDays { get; set; } = 90;

    public int PurgeBatchSize { get; set; } = 200;

    public int MaxContextCharacters { get; set; } = 6_000;

    public int ReindexProductLimit { get; set; } = 500;

    public string FallbackAnswer { get; set; } =
        "متأسفم، اطلاعاتی برای پاسخ به این پرسش پیدا نکردم. می‌توانید درخواست پشتیبانی ثبت کنید تا کارشناسان ما پاسخ دهند.";

    public string DegradedAnswer { get; set; } =
        "در حال حاضر امکان پاسخ‌گویی هوشمند فراهم نیست. می‌توانید درخواست پشتیبانی ثبت کنید تا کارشناسان ما پاسخ دهند.";

    public bool IsProviderConfigured =>
        !string.IsNullOrWhiteSpace(BaseUrl) && !string.IsNullOrWhiteSpace(ApiKey);
}
