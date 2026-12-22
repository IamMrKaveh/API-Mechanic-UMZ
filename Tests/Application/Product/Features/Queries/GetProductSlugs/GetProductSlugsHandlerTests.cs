using Application.Product.Contracts;
using Application.Product.Features.Queries.GetProductSlugs;
using Application.Product.Features.Shared;
using SharedKernel.Models;
using Tests.TestInfrastructure.Assertions;

namespace Tests.Application.Product.Features.Queries.GetProductSlugs;

public class GetProductSlugsHandlerTests
{
    private readonly IProductQueryService _productQueryService = Substitute.For<IProductQueryService>();
    private readonly GetProductSlugsHandler _sut;

    public GetProductSlugsHandlerTests()
    {
        _sut = new GetProductSlugsHandler(_productQueryService);
    }

    [Fact]
    public async Task Handle_ReturnsSuccessWithQueryServicePayload()
    {
        var expected = new PaginatedResult<ProductSlugDto>(
            new List<ProductSlugDto>
            {
                new(Guid.NewGuid(), "oil-filter", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc))
            },
            1,
            1,
            100);

        _productQueryService
            .GetPublicProductSlugsAsync(1, 100, Arg.Any<CancellationToken>())
            .Returns(expected);

        var result = await _sut.Handle(new GetProductSlugsQuery(), CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.ShouldBeSameAs(expected);
    }

    [Fact]
    public async Task Handle_MapsPagingParametersToQueryService()
    {
        var expected = new PaginatedResult<ProductSlugDto>(new List<ProductSlugDto>(), 0, 2, 25);

        _productQueryService
            .GetPublicProductSlugsAsync(2, 25, Arg.Any<CancellationToken>())
            .Returns(expected);

        var result = await _sut.Handle(new GetProductSlugsQuery(2, 25), CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.ShouldBeSameAs(expected);
        await _productQueryService.Received(1).GetPublicProductSlugsAsync(2, 25, Arg.Any<CancellationToken>());
    }
}
