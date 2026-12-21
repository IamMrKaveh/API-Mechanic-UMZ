using Application.Notification.Features.Commands.UpdateNotificationPreferences;
using Application.Notification.Features.Queries.GetNotificationPreferences;
using Application.Notification.Features.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Presentation.Base.Responses;
using Presentation.Common.Interfaces;
using Presentation.Common.Mappers;
using Presentation.Notification.Endpoints;
using Presentation.Notification.Requests;

namespace Tests.Presentation.Notification.Endpoints;

public class NotificationPreferencesControllerTests
{
    private readonly IMediator _mediator = Substitute.For<IMediator>();
    private readonly NotificationPreferencesController _controller;

    public NotificationPreferencesControllerTests()
    {
        _controller = new NotificationPreferencesController(_mediator);

        var services = new ServiceCollection();
        services.AddSingleton<IHttpResultMapper>(new HttpResultMapper());
        services.AddLogging();
        _controller.ControllerContext.HttpContext = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider(),
        };
    }

    [Fact]
    public void Controller_HasAuthorizeAttribute()
    {
        typeof(NotificationPreferencesController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .ShouldNotBeEmpty();
    }

    [Fact]
    public async Task GetPreferences_Success_Returns200WithTypes()
    {
        var dto = new NotificationPreferenceDto
        {
            Types =
            [
                new NotificationTypeOptionDto { Value = "OrderPlaced", DisplayName = "سفارش", Category = "Orders", IsEnabled = true },
                new NotificationTypeOptionDto { Value = "Promotion", DisplayName = "تبلیغات", Category = "Marketing", IsEnabled = false },
            ],
        };
        _mediator.Send(Arg.Any<GetNotificationPreferencesQuery>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<NotificationPreferenceDto>.Success(dto));

        var result = await _controller.GetPreferences(CancellationToken.None);

        var objectResult = result.ShouldBeAssignableTo<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status200OK);
        var body = objectResult.Value.ShouldBeOfType<ApiResponse<NotificationPreferenceDto>>();
        body.Data!.Types.Count.ShouldBe(2);
        body.Data.Types[0].Value.ShouldBe("OrderPlaced");
        body.Data.Types[1].IsEnabled.ShouldBeFalse();
    }

    [Fact]
    public async Task GetPreferences_Failure_ReturnsMappedError()
    {
        _mediator.Send(Arg.Any<GetNotificationPreferencesQuery>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<NotificationPreferenceDto>.Failure("preferences unavailable"));

        var result = await _controller.GetPreferences(CancellationToken.None);

        var objectResult = result.ShouldBeAssignableTo<ObjectResult>();
        ((int)objectResult.StatusCode!).ShouldNotBe(200);
    }

    [Fact]
    public async Task UpdatePreferences_Success_SendsCommandWithDisabledTypesAndReturns200()
    {
        _mediator.Send(Arg.Any<UpdateNotificationPreferencesCommand>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<MediatR.Unit>.Success(MediatR.Unit.Value));

        var request = new UpdateNotificationPreferencesRequest(["Promotion", "Newsletter"]);

        var result = await _controller.UpdatePreferences(request, CancellationToken.None);

        var objectResult = result.ShouldBeAssignableTo<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status200OK);
        await _mediator.Received(1).Send(
            Arg.Is<UpdateNotificationPreferencesCommand>(c =>
                c != null && c.DisabledTypeNames.SequenceEqual(new[] { "Promotion", "Newsletter" })),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdatePreferences_Failure_ReturnsMappedError()
    {
        _mediator.Send(Arg.Any<UpdateNotificationPreferencesCommand>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<MediatR.Unit>.Failure("update failed"));

        var request = new UpdateNotificationPreferencesRequest(["Promotion"]);

        var result = await _controller.UpdatePreferences(request, CancellationToken.None);

        var objectResult = result.ShouldBeAssignableTo<ObjectResult>();
        ((int)objectResult.StatusCode!).ShouldNotBe(200);
    }
}
