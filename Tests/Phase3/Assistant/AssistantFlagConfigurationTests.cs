using System.Text.Json;
using SharedContracts.FeatureManagement;

namespace Tests.Phase3.Assistant;

public class AssistantFlagConfigurationTests
{
    [Fact]
    public void CommittedConfiguration_KeepsTheAssistantDisabledAndUnconfigured()
    {
        var path = Path.Combine(RepositoryRoot(), "Presentation", "appsettings.json");
        var json = File.ReadAllText(path);
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });

        var root = document.RootElement;
        root.GetProperty("FeatureManagement").GetProperty(FeatureFlags.AiAssistant).GetBoolean()
            .ShouldBeFalse();
        var section = root.GetProperty("AiAssistant");
        section.GetProperty("BaseUrl").GetString().ShouldBeNullOrEmpty();
        section.GetProperty("ApiKey").GetString().ShouldBeNullOrEmpty();
        section.GetProperty("TimeoutSeconds").GetInt32().ShouldBeGreaterThan(0);
        section.GetProperty("MaxOutputTokens").GetInt32().ShouldBeGreaterThan(0);
        section.GetProperty("DailyTokenBudget").GetInt32().ShouldBeGreaterThan(0);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "API.sln")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root.");
    }
}
