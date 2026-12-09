using Domain.Audit.Entities;
using Domain.Audit.Interfaces;
using Domain.User.ValueObjects;
using Infrastructure.Audit.Services;
using Microsoft.AspNetCore.Http;
using SharedKernel.ValueObjects;

namespace Tests.Infrastructure.Audit.Services;

public class AuditServiceTests : HandlerTestBase
{
    private readonly IAuditRepository _auditRepository = Substitute.For<IAuditRepository>();
    private readonly IAuditMaskingService _maskingService = Substitute.For<IAuditMaskingService>();
    private readonly IHttpContextAccessor _httpContextAccessor = Substitute.For<IHttpContextAccessor>();
    private readonly ILogger<AuditService> _logger = Substitute.For<ILogger<AuditService>>();
    private readonly AuditService _sut;

    public AuditServiceTests()
    {
        _maskingService.MaskSensitiveData(Arg.Any<string>()).Returns(call => call.Arg<string>());
        _sut = new AuditService(
            _auditRepository, _maskingService, _httpContextAccessor, UnitOfWork, _logger);
    }

    [Fact]
    public async Task LogAsync_MasksDetailsPersistsLogAndSaves()
    {
        var userId = UserId.NewId();
        _maskingService.MaskSensitiveData("raw details").Returns("masked details");
        AuditLog? captured = null;
        await _auditRepository.AddAuditLogAsync(Arg.Do<AuditLog>(l => captured = l), Arg.Any<CancellationToken>());

        await _sut.LogAsync(
            "OrderEvent", "OrderCreated", IpAddress.Create("127.0.0.1"), userId,
            "Order", "order-1", "raw details", "agent/1.0", CancellationToken.None);

        captured.ShouldNotBeNull();
        captured!.EventType.ShouldBe("OrderEvent");
        captured.Action.ShouldBe("OrderCreated");
        captured.UserId.ShouldBe(userId);
        captured.EntityType.ShouldBe("Order");
        captured.EntityId.ShouldBe("order-1");
        captured.Details.ShouldBe("masked details");
        captured.UserAgent.ShouldBe("agent/1.0");
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LogAsync_WhenDetailsAreNull_SkipsMasking()
    {
        await _sut.LogAsync(
            "Information", "NullDetailsCheck", IpAddress.System, null, null, null, null, null, CancellationToken.None);

        _maskingService.DidNotReceiveWithAnyArgs().MaskSensitiveData(default!);
        await _auditRepository.Received(1).AddAuditLogAsync(
            Arg.Is<AuditLog>(l => l!.Details == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LogAsync_WhenRepositoryThrows_LogsErrorAndDoesNotPropagate()
    {
        _auditRepository.AddAuditLogAsync(Arg.Any<AuditLog>(), Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("db down"));

        await _sut.LogAsync(
            "Error", "Boom", IpAddress.System, null, null, null, "details", null, CancellationToken.None);

        await UnitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    // Regression: the level helpers used to pass an empty action, which
    // AuditLog.Create rejects via Guard.Against.NullOrWhiteSpace; LogAsync
    // swallowed the failure, so nothing was ever persisted (and an error was
    // logged on every call). They now pass the level name as the action.
    [Theory]
    [InlineData("info", "Information", "all good")]
    [InlineData("debug", "Debug", "trace details")]
    [InlineData("warn", "Warning", "watch out")]
    [InlineData("error", "Error", "broken")]
    public async Task LevelHelpers_PersistLogWithLevelAsAction(string level, string eventType, string details)
    {
        AuditLog? captured = null;
        await _auditRepository.AddAuditLogAsync(Arg.Do<AuditLog>(l => captured = l), Arg.Any<CancellationToken>());

        Task act = level switch
        {
            "info" => _sut.LogInformationAsync(details, CancellationToken.None),
            "debug" => _sut.LogDebugAsync(details, CancellationToken.None),
            "warn" => _sut.LogWarningAsync(details, CancellationToken.None),
            _ => _sut.LogErrorAsync(details, CancellationToken.None)
        };

        await act;

        captured.ShouldNotBeNull();
        captured!.EventType.ShouldBe(eventType);
        captured.Action.ShouldBe(eventType);
        captured.Details.ShouldBe(details);
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LogSecurityEventAsync_MapsActionIpAndUser()
    {
        var userId = UserId.NewId();
        AuditLog? captured = null;
        await _auditRepository.AddAuditLogAsync(Arg.Do<AuditLog>(l => captured = l), Arg.Any<CancellationToken>());

        await _sut.LogSecurityEventAsync(
            "LoginFailed", "bad password", IpAddress.Create("10.0.0.1"), userId, CancellationToken.None);

        captured.ShouldNotBeNull();
        captured!.EventType.ShouldBe("SecurityEvent");
        captured.Action.ShouldBe("LoginFailed");
        captured.IpAddress.ShouldBe("10.0.0.1");
        captured.UserId.ShouldBe(userId);
    }

    [Fact]
    public async Task LogSystemEventAsync_MapsActionAndDetails()
    {
        AuditLog? captured = null;
        await _auditRepository.AddAuditLogAsync(Arg.Do<AuditLog>(l => captured = l), Arg.Any<CancellationToken>());

        await _sut.LogSystemEventAsync("CacheWarmed", "ok", CancellationToken.None);

        captured.ShouldNotBeNull();
        captured!.EventType.ShouldBe("SystemEvent");
        captured.Action.ShouldBe("CacheWarmed");
        captured.Details.ShouldBe("ok");
    }

    [Fact]
    public async Task LogOrderEventAsync_SetsOrderEntityReference()
    {
        var orderId = global::Domain.Order.ValueObjects.OrderId.NewId();
        AuditLog? captured = null;
        await _auditRepository.AddAuditLogAsync(Arg.Do<AuditLog>(l => captured = l), Arg.Any<CancellationToken>());

        await _sut.LogOrderEventAsync(
            orderId, "OrderPaid", IpAddress.Create("127.0.0.1"), null, "paid", CancellationToken.None);

        captured.ShouldNotBeNull();
        captured!.EventType.ShouldBe("OrderEvent");
        captured.EntityType.ShouldBe("Order");
        captured.EntityId.ShouldBe(orderId.Value.ToString());
    }

    [Fact]
    public async Task LogPaymentEventAsync_SetsPaymentEntityReference()
    {
        var paymentId = global::Domain.Payment.ValueObjects.PaymentTransactionId.NewId();
        AuditLog? captured = null;
        await _auditRepository.AddAuditLogAsync(Arg.Do<AuditLog>(l => captured = l), Arg.Any<CancellationToken>());

        await _sut.LogPaymentEventAsync(
            paymentId, "PaymentVerified", IpAddress.Create("127.0.0.1"), null, null, CancellationToken.None);

        captured.ShouldNotBeNull();
        captured!.EventType.ShouldBe("PaymentEvent");
        captured.EntityType.ShouldBe("Payment");
        captured.EntityId.ShouldBe(paymentId.Value.ToString());
    }

    [Fact]
    public async Task LogAsync_FallsBackToHttpContextUserAgentWhenNotProvided()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.UserAgent = "test-agent/2.0";
        _httpContextAccessor.HttpContext.Returns(httpContext);
        AuditLog? captured = null;
        await _auditRepository.AddAuditLogAsync(Arg.Do<AuditLog>(l => captured = l), Arg.Any<CancellationToken>());

        await _sut.LogAsync(
            "Information", "UserAgentFallbackCheck", IpAddress.System, null, null, null, "d", null, CancellationToken.None);

        captured.ShouldNotBeNull();
        captured!.UserAgent.ShouldBe("test-agent/2.0");
    }
}
