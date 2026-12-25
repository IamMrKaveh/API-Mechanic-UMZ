using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Application.Auth.Features.Shared;
using Application.Common.Interfaces;
using Application.Vendor.Contracts;
using Application.Vendor.Features.Commands.ApproveVendor;
using Application.Vendor.Features.Commands.RejectVendor;
using Application.Vendor.Features.Commands.SubmitVendorApplication;
using Application.Vendor.Features.Commands.SuspendVendor;
using Application.Vendor.Features.Queries.GetAdminVendors;
using Application.Vendor.Features.Queries.GetMyVendors;
using Application.Vendor.Features.Queries.GetVendorByIdForMember;
using Application.Vendor.Features.Shared;
using global::Domain.Security.ValueObjects;
using global::Domain.Vendor.Enums;
using Infrastructure.Auth.Services;
using Infrastructure.Persistence.Interceptors;
using Infrastructure.Persistence.Outbox;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Presentation.Common.Interfaces;
using Presentation.Common.Mappers;
using Presentation.Vendor.Endpoints;
using Presentation.Vendor.Requests;
using SharedContracts.FeatureManagement;
using SharedKernel.Constants;
using Swashbuckle.AspNetCore.Annotations;
using VendorAggregate = global::Domain.Vendor.Aggregates.Vendor;

namespace Tests.Phase3.Vendor;

public class VendorQuerySecurityAndControllerTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 11, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void AppRoles_Vendor_IsDefinedAndDistinct()
    {
        AppRoles.Vendor.ShouldBe("Vendor");
        AppRoles.Vendor.ShouldNotBe(AppRoles.User);
        AppRoles.Vendor.ShouldNotBe(AppRoles.Admin);
    }

    [Fact]
    public async Task GetMyVendors_ReturnsOnlyCurrentUsersMemberships()
    {
        var queryService = Substitute.For<IVendorQueryService>();
        var currentUser = Substitute.For<ICurrentUserService>();
        var features = Substitute.For<IFeatureManager>();
        var userId = Guid.NewGuid();
        currentUser.UserId.Returns(userId);
        features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(true);
        queryService.ListForUserAsync(userId, Arg.Any<CancellationToken>())
            .Returns([new VendorDto { Id = Guid.NewGuid(), Name = "فروشنده الف" }]);

        var result = await new GetMyVendorsHandler(queryService, currentUser, features)
            .Handle(new GetMyVendorsQuery(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Count.ShouldBe(1);
        await queryService.Received(1).ListForUserAsync(userId, Arg.Any<CancellationToken>());
        await queryService.DidNotReceive().ListForUserAsync(Arg.Is<Guid>(g => g != userId), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetMyVendors_WhenFlagOffOrUnauthenticated_DoesNotQuery()
    {
        var queryService = Substitute.For<IVendorQueryService>();
        var currentUser = Substitute.For<ICurrentUserService>();
        var features = Substitute.For<IFeatureManager>();
        features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(false);
        currentUser.UserId.Returns(Guid.NewGuid());

        var off = await new GetMyVendorsHandler(queryService, currentUser, features)
            .Handle(new GetMyVendorsQuery(), CancellationToken.None);
        off.IsFailure.ShouldBeTrue();

        features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(true);
        currentUser.UserId.Returns((Guid?)null);
        var unauth = await new GetMyVendorsHandler(queryService, currentUser, features)
            .Handle(new GetMyVendorsQuery(), CancellationToken.None);
        unauth.Error.Type.ShouldBe(ErrorType.Unauthorized);

        await queryService.DidNotReceiveWithAnyArgs().ListForUserAsync(default, default);
    }

    [Fact]
    public async Task GetVendorById_AllowsMemberOrAdmin_ButHidesVendorFromOutsiders()
    {
        var queryService = Substitute.For<IVendorQueryService>();
        var currentUser = Substitute.For<ICurrentUserService>();
        var features = Substitute.For<IFeatureManager>();
        var userId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(true);
        currentUser.UserId.Returns(userId);

        var dto = new VendorDto
        {
            Id = vendorId,
            Members = [new VendorMemberDto { UserId = userId, Role = "Owner" }]
        };
        queryService.GetByIdAsync(vendorId, Arg.Any<CancellationToken>()).Returns(dto);

        var handler = new GetVendorByIdForMemberHandler(queryService, currentUser, features);

        (await handler.Handle(new GetVendorByIdForMemberQuery(vendorId), CancellationToken.None)).IsSuccess.ShouldBeTrue();

        currentUser.UserId.Returns(otherId);
        currentUser.IsAdmin.Returns(false);
        var outsider = await handler.Handle(new GetVendorByIdForMemberQuery(vendorId), CancellationToken.None);
        outsider.IsSuccess.ShouldBeFalse();
        outsider.Error.Type.ShouldBe(ErrorType.NotFound);

        currentUser.IsAdmin.Returns(true);
        (await handler.Handle(new GetVendorByIdForMemberQuery(vendorId), CancellationToken.None)).IsSuccess.ShouldBeTrue();

        currentUser.IsAdmin.Returns(false);
        features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(false);
        (await handler.Handle(new GetVendorByIdForMemberQuery(vendorId), CancellationToken.None)).IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public async Task GetAdminVendors_EnforcesAdminStatusValidationAndFlag()
    {
        var queryService = Substitute.For<IVendorQueryService>();
        var currentUser = Substitute.For<ICurrentUserService>();
        var features = Substitute.For<IFeatureManager>();
        currentUser.IsAdmin.Returns(true);
        features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(true);
        queryService.ListAsync("Approved", "فروشگاه", Arg.Any<CancellationToken>()).Returns([new VendorDto()]);

        var handler = new GetAdminVendorsHandler(queryService, currentUser, features);

        (await handler.Handle(new GetAdminVendorsQuery("approved", "فروشگاه"), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        await queryService.Received(1).ListAsync("Approved", "فروشگاه", Arg.Any<CancellationToken>());

        (await handler.Handle(new GetAdminVendorsQuery("99", null), CancellationToken.None)).Error.Type
            .ShouldBe(ErrorType.Validation);
        (await handler.Handle(new GetAdminVendorsQuery("Unknown", null), CancellationToken.None)).Error.Type
            .ShouldBe(ErrorType.Validation);

        currentUser.IsAdmin.Returns(false);
        (await handler.Handle(new GetAdminVendorsQuery(null, null), CancellationToken.None)).Error.Type
            .ShouldBe(ErrorType.Forbidden);

        currentUser.IsAdmin.Returns(true);
        features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(false);
        (await handler.Handle(new GetAdminVendorsQuery(null, null), CancellationToken.None)).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Controllers_HaveAuthorizationAndUniqueOperationIds()
    {
        var vendorsAuthorize = typeof(VendorsController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), false)
            .OfType<AuthorizeAttribute>().ToList();
        vendorsAuthorize.ShouldNotBeEmpty();

        var adminAuthorize = typeof(AdminVendorsController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), false)
            .OfType<AuthorizeAttribute>().ToList();
        adminAuthorize.ShouldNotBeEmpty();
        adminAuthorize[0].Roles.ShouldBe(AppRoles.Admin);

        foreach (var type in new[] { typeof(VendorsController), typeof(AdminVendorsController) })
        {
            type.GetCustomAttributes(typeof(AllowAnonymousAttribute), false).ShouldBeEmpty();
            foreach (var method in type.GetMethods().Where(m => m.DeclaringType == type))
                method.GetCustomAttributes(typeof(AllowAnonymousAttribute), false).ShouldBeEmpty();
        }

        var operationIds = new[] { typeof(VendorsController), typeof(AdminVendorsController) }
            .SelectMany(t => t.GetMethods())
            .Select(m => m.GetCustomAttributes(typeof(SwaggerOperationAttribute), false)
                .OfType<SwaggerOperationAttribute>().FirstOrDefault()?.OperationId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToList();

        operationIds.ShouldNotBeEmpty();
        operationIds.Distinct().Count().ShouldBe(operationIds.Count);
    }

    [Fact]
    public async Task Controllers_MapIfMatchAndEtagCorrectly()
    {
        var mediator = Substitute.For<IMediator>();
        var services = new ServiceCollection();
        services.AddSingleton<IHttpResultMapper>(new HttpResultMapper());

        var rawBytes = Guid.NewGuid().ToByteArray();
        var rowVersion = Convert.ToBase64String(rawBytes);
        var vendorId = Guid.NewGuid();
        var dto = new VendorDto { Id = vendorId, RowVersion = rowVersion };

        mediator.Send(Arg.Any<GetVendorByIdForMemberQuery>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<VendorDto>.Success(dto));
        mediator.Send(Arg.Any<ApproveVendorCommand>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<VendorDto>.Success(dto));
        mediator.Send(Arg.Any<SubmitVendorApplicationCommand>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<VendorDto>.Success(dto));

        var vendors = new VendorsController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() } }
        };

        var getResult = await vendors.GetById(vendorId, CancellationToken.None);
        getResult.ShouldBeOfType<OkObjectResult>();
        vendors.Response.Headers["ETag"].ToString().ShouldBe($"\"{rowVersion}\"");

        var admin = new AdminVendorsController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() } }
        };

        var approveResult = await admin.Approve(vendorId, new ApproveVendorRequest("ok"), $"\"{rowVersion}\"", CancellationToken.None);
        approveResult.ShouldBeOfType<OkObjectResult>();
        await mediator.Received(1).Send(
            Arg.Is<ApproveVendorCommand>(c => c!.Id == vendorId && c.RowVersion == rowVersion),
            Arg.Any<CancellationToken>());

        var createResult = await vendors.SubmitApplication(
            new SubmitVendorApplicationRequest("فروشگاه", "شرکت", "123", null, "تهران", "12345", "02112345678", null),
            CancellationToken.None);
        ((ObjectResult)createResult).StatusCode.ShouldBe(StatusCodes.Status201Created);
    }

    [Fact]
    public void VendorHttp_StripsQuotesAndFormatsETag()
    {
        VendorHttp.StripIfMatch("\"abc\"").ShouldBe("abc");
        VendorHttp.StripIfMatch(" abc ").ShouldBe("abc");
        VendorHttp.StripIfMatch(" ").ShouldBeNull();

        var response = new DefaultHttpContext().Response;
        VendorHttp.WriteETag(response, "xyz");
        response.Headers["ETag"].ToString().ShouldBe("\"xyz\"");
    }

    [Fact]
    public void JwtClaims_WithVendorFlag_AddVendorRoleAlongsideUserAndAdmin()
    {
        var user = new UserBuilder().WithPhoneNumber(new PhoneNumberBuilder().Build()).Build();
        var sessionId = SessionId.NewId();

        var vendorClaims = JwtTokenGenerator.BuildClaims(user, sessionId, isVendor: true);
        vendorClaims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value)
            .ShouldBe(["User", "Vendor"], ignoreOrder: true);

        user.PromoteToAdmin();
        var adminVendorClaims = JwtTokenGenerator.BuildClaims(user, sessionId, isVendor: true);
        adminVendorClaims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value)
            .ShouldContain(AppRoles.Admin);
        adminVendorClaims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value)
            .ShouldContain(AppRoles.Vendor);

        var normalClaims = JwtTokenGenerator.BuildClaims(user, sessionId, isVendor: false);
        normalClaims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value)
            .ShouldNotContain(AppRoles.Vendor);
    }

    [Fact]
    public void JwtTokenGenerator_WhenMarketplaceFlagOff_DoesNotTouchDatabase()
    {
        var options = Options.Create(new JwtOptions
        {
            Key = "test-signing-key-with-at-least-32-characters-length",
            Issuer = "issuer",
            Audience = "audience",
            AccessTokenExpirationMinutes = 30,
            RefreshTokenExpirationDays = 7
        });

        using var dbContext = CreateOfflineDbContext();

        var features = Substitute.For<IFeatureManager>();
        features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(false);

        var generator = new JwtTokenGenerator(options, dbContext, features);
        var user = new UserBuilder().WithPhoneNumber(new PhoneNumberBuilder().Build()).Build();

        var token = generator.GenerateAccessToken(user, SessionId.NewId());
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        jwt.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value)
            .ShouldNotContain(AppRoles.Vendor);
    }

    [Fact]
    public void JwtTokenGenerator_WithoutContextOrFeatureManager_DoesNotEmitVendorRole()
    {
        var options = Options.Create(new JwtOptions
        {
            Key = "test-signing-key-with-at-least-32-characters-length",
            Issuer = "issuer",
            Audience = "audience",
            AccessTokenExpirationMinutes = 30,
            RefreshTokenExpirationDays = 7
        });
        var generator = new JwtTokenGenerator(options);
        var user = new UserBuilder().WithPhoneNumber(new PhoneNumberBuilder().Build()).Build();

        var token = generator.GenerateAccessToken(user, SessionId.NewId());
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        jwt.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value)
            .ShouldNotContain(AppRoles.Vendor);
    }

    private static DBContext CreateOfflineDbContext()
    {
        var options = new DbContextOptionsBuilder<DBContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=offline;Username=none;Password=none;Timeout=1;Command Timeout=1")
            .Options;

        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(Now);

        return new DBContext(
            options,
            new AuditableEntityInterceptor(clock),
            new DomainEventInterceptor(new OutboxEventTypeRegistry(), Substitute.For<ILogger<DomainEventInterceptor>>()));
    }
}
