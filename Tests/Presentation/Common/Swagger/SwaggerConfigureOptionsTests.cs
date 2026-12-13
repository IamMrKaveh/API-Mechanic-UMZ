using Asp.Versioning;
using Asp.Versioning.ApiExplorer;
using Microsoft.OpenApi;
using Presentation.Common.Swagger;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Tests.Presentation.Common.Swagger;

public class SwaggerConfigureOptionsTests
{
    private static SwaggerConfigureOptions BuildSut(params ApiVersionDescription[] descriptions)
    {
        var provider = Substitute.For<IApiVersionDescriptionProvider>();
        provider.ApiVersionDescriptions.Returns(descriptions);
        return new SwaggerConfigureOptions(provider);
    }

    private static IDictionary<string, OpenApiInfo> GetDocs(SwaggerGenOptions options) =>
        options.SwaggerGeneratorOptions.SwaggerDocs;

    [Fact]
    public void Configure_WithSingleVersion_RegistersDocWithTitleAndVersion()
    {
        var sut = BuildSut(new ApiVersionDescription(new ApiVersion(1, 0), "v1", false));
        var options = new SwaggerGenOptions();

        sut.Configure(options);

        var docs = GetDocs(options);
        docs.Count.ShouldBe(1);
        docs["v1"].Title.ShouldBe("Ledka API");
        docs["v1"].Version.ShouldBe("1.0");
        docs["v1"].Description.ShouldBeNull();
    }

    [Fact]
    public void Configure_WithDeprecatedVersion_SetsDeprecatedDescription()
    {
        var sut = BuildSut(new ApiVersionDescription(new ApiVersion(0, 9), "v0.9", true));
        var options = new SwaggerGenOptions();

        sut.Configure(options);

        GetDocs(options)["v0.9"].Description.ShouldBe("این نسخه منسوخ شده است.");
    }

    [Fact]
    public void Configure_WithMultipleVersions_RegistersDocPerVersion()
    {
        var sut = BuildSut(
            new ApiVersionDescription(new ApiVersion(1, 0), "v1", false),
            new ApiVersionDescription(new ApiVersion(2, 0), "v2", false));
        var options = new SwaggerGenOptions();

        sut.Configure(options);

        var docs = GetDocs(options);
        docs.Count.ShouldBe(2);
        docs["v2"].Version.ShouldBe("2.0");
    }

    [Fact]
    public void Configure_WithNoVersions_RegistersNoDocs()
    {
        var sut = BuildSut();
        var options = new SwaggerGenOptions();

        sut.Configure(options);

        GetDocs(options).Count.ShouldBe(0);
    }
}
