using Application.Common.Events;
using Application.Experiment.Contracts;
using Application.Experiment.EventHandlers;
using Application.Experiment.Services;
using Domain.Experiment.Entities;
using Domain.Experiment.Interfaces;
using Domain.Experiment.Services;
using Domain.Experiment.ValueObjects;
using Domain.Order.Events;
using Domain.Order.ValueObjects;
using Domain.Payment.ValueObjects;
using Domain.User.ValueObjects;
using SharedContracts.FeatureManagement;
using ExperimentEntity = Domain.Experiment.Aggregates.Experiment;

namespace Tests.Application.Experiment;

public class ExperimentAssignmentServiceTests : HandlerTestBase
{
    private readonly IExperimentRepository _repository = Substitute.For<IExperimentRepository>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();

    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    public ExperimentAssignmentServiceTests()
    {
        SetUtcNow(Now);
        _features.IsEnabledAsync(FeatureFlags.ABTesting).Returns(true);
    }

    private ExperimentAssignmentService CreateService() => new(_repository, _features, DateTimeProvider);

    private static ExperimentEntity RunningExperiment(string key = "checkout-layout")
    {
        var experiment = ExperimentEntity.Create(
            ExperimentKey.Create(key),
            "آزمایش",
            null,
            [ExperimentVariant.Create("control", 50), ExperimentVariant.Create("treatment", 50)],
            100,
            "conversion",
            null,
            null,
            Now);

        experiment.Start(Now);
        experiment.ClearDomainEvents();
        return experiment;
    }

    [Fact]
    public async Task ResolveAsync_ReturnsNothingWhenTheFlagIsOff()
    {
        _features.IsEnabledAsync(FeatureFlags.ABTesting).Returns(false);

        var result = await CreateService().ResolveAsync(
            new ExperimentSubject(Guid.NewGuid(), null),
            recordExposure: true,
            CancellationToken.None);

        result.ShouldBeEmpty();
        await _repository.DidNotReceive().ListActiveAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResolveAsync_ReturnsNothingForAnUnresolvedSubject()
    {
        var result = await CreateService().ResolveAsync(
            new ExperimentSubject(null, null),
            recordExposure: true,
            CancellationToken.None);

        result.ShouldBeEmpty();
    }

    [Fact]
    public async Task ResolveAsync_PersistsTheFirstAssignmentAndRecordsOneExposure()
    {
        var experiment = RunningExperiment();
        _repository.ListActiveAsync(Now, Arg.Any<CancellationToken>()).Returns([experiment]);
        _repository.GetAssignmentAsync(experiment.Id, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((ExperimentAssignment?)null);
        _repository.TryAddAssignmentAsync(Arg.Any<ExperimentAssignment>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _repository.TryAddExposureAsync(Arg.Any<ExperimentExposure>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var subject = new ExperimentSubject(Guid.NewGuid(), null);

        var result = await CreateService().ResolveAsync(subject, recordExposure: true, CancellationToken.None);

        result.Count.ShouldBe(1);
        result[0].ExperimentKey.ShouldBe("checkout-layout");
        result[0].IsNew.ShouldBeTrue();

        await _repository.Received(1).TryAddAssignmentAsync(
            Arg.Any<ExperimentAssignment>(),
            Arg.Any<CancellationToken>());
        await _repository.Received(1).TryAddExposureAsync(
            Arg.Any<ExperimentExposure>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResolveAsync_ReusesThePersistedAssignmentAndKeepsTheVariantStable()
    {
        var experiment = RunningExperiment();
        var subjectKey = ExperimentAssignmentCalculator.BuildSubjectKey(null, "guest-token");
        var persisted = ExperimentAssignment.Create(
            experiment.Id,
            subjectKey,
            "treatment",
            null,
            null,
            Now);

        _repository.ListActiveAsync(Now, Arg.Any<CancellationToken>()).Returns([experiment]);
        _repository.GetAssignmentAsync(experiment.Id, subjectKey, Arg.Any<CancellationToken>())
            .Returns(persisted);
        _repository.TryAddExposureAsync(Arg.Any<ExperimentExposure>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await CreateService().ResolveAsync(
            new ExperimentSubject(null, "guest-token"),
            recordExposure: true,
            CancellationToken.None);

        result.Count.ShouldBe(1);
        result[0].VariantKey.ShouldBe("treatment");
        result[0].IsNew.ShouldBeFalse();

        await _repository.DidNotReceive().TryAddAssignmentAsync(
            Arg.Any<ExperimentAssignment>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResolveAsync_FallsBackToThePersistedRowWhenAConcurrentInsertWins()
    {
        var experiment = RunningExperiment();
        var subjectKey = ExperimentAssignmentCalculator.BuildSubjectKey(null, "guest-token");
        var persisted = ExperimentAssignment.Create(experiment.Id, subjectKey, "control", null, null, Now);

        _repository.ListActiveAsync(Now, Arg.Any<CancellationToken>()).Returns([experiment]);
        _repository.GetAssignmentAsync(experiment.Id, subjectKey, Arg.Any<CancellationToken>())
            .Returns((ExperimentAssignment?)null, persisted);
        _repository.TryAddAssignmentAsync(Arg.Any<ExperimentAssignment>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _repository.TryAddExposureAsync(Arg.Any<ExperimentExposure>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await CreateService().ResolveAsync(
            new ExperimentSubject(null, "guest-token"),
            recordExposure: false,
            CancellationToken.None);

        result.Count.ShouldBe(1);
        result[0].VariantKey.ShouldBe("control");
        result[0].IsNew.ShouldBeFalse();
    }

    [Fact]
    public async Task MergeGuestAssignmentsAsync_CopiesTheGuestVariantAndExposure()
    {
        var experiment = RunningExperiment();
        var userId = Guid.NewGuid();
        var guestToken = "guest-42";
        var guestSubjectKey = ExperimentAssignmentCalculator.BuildSubjectKey(null, guestToken);
        var userSubjectKey = ExperimentAssignmentCalculator.BuildSubjectKey(userId, null);

        var guestAssignment = ExperimentAssignment.Create(
            experiment.Id,
            guestSubjectKey,
            "treatment",
            null,
            guestToken,
            Now);

        _repository.ListGuestAssignmentsAsync(guestToken, Arg.Any<CancellationToken>()).Returns([guestAssignment]);
        _repository.GetAssignmentAsync(experiment.Id, userSubjectKey, Arg.Any<CancellationToken>())
            .Returns((ExperimentAssignment?)null);
        _repository.ExposureExistsAsync(experiment.Id, guestSubjectKey, Arg.Any<CancellationToken>())
            .Returns(true);
        _repository.TryAddAssignmentAsync(Arg.Any<ExperimentAssignment>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _repository.TryAddExposureAsync(Arg.Any<ExperimentExposure>(), Arg.Any<CancellationToken>())
            .Returns(true);

        await CreateService().MergeGuestAssignmentsAsync(userId, guestToken, CancellationToken.None);

        await _repository.Received(1).TryAddAssignmentAsync(
            Arg.Is<ExperimentAssignment>(a => a != null && a.SubjectKey == userSubjectKey && a.VariantKey == "treatment"),
            Arg.Any<CancellationToken>());
        await _repository.Received(1).TryAddExposureAsync(
            Arg.Is<ExperimentExposure>(e => e != null && e.SubjectKey == userSubjectKey && e.VariantKey == "treatment"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OrderPaidHandler_RecordsOneConversionPerOrderAndExperiment()
    {
        var experiment = RunningExperiment();
        var userId = UserId.From(Guid.NewGuid());
        var subjectKey = ExperimentAssignmentCalculator.BuildSubjectKey(userId.Value, null);
        var assignment = ExperimentAssignment.Create(
            experiment.Id,
            subjectKey,
            "treatment",
            userId.Value,
            null,
            Now);

        _repository.ListAssignmentsAsync(subjectKey, Arg.Any<CancellationToken>()).Returns([assignment]);
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns([experiment]);
        _repository.TryAddConversionAsync(Arg.Any<ExperimentConversion>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new OrderPaidExperimentHandler(_repository, _features, DateTimeProvider);
        var orderId = OrderId.From(Guid.NewGuid());

        var notification = new DomainEventNotification<OrderPaidEvent>(
            new OrderPaidEvent(
                orderId,
                OrderNumber.Create("ORD-1405-0001"),
                userId,
                PaymentTransactionId.NewId(),
                250_000m,
                "IRT"));

        await handler.Handle(notification, CancellationToken.None);
        await handler.Handle(notification, CancellationToken.None);

        await _repository.Received(2).TryAddConversionAsync(
            Arg.Is<ExperimentConversion>(c => c != null && c.OrderId == orderId.Value && c.VariantKey == "treatment"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OrderPaidHandler_DoesNothingWhenTheFlagIsOff()
    {
        _features.IsEnabledAsync(FeatureFlags.ABTesting).Returns(false);

        var handler = new OrderPaidExperimentHandler(_repository, _features, DateTimeProvider);
        var notification = new DomainEventNotification<OrderPaidEvent>(
            new OrderPaidEvent(
                OrderId.From(Guid.NewGuid()),
                OrderNumber.Create("ORD-1405-0002"),
                UserId.From(Guid.NewGuid()),
                PaymentTransactionId.NewId(),
                100_000m,
                "IRT"));

        await handler.Handle(notification, CancellationToken.None);

        await _repository.DidNotReceive().TryAddConversionAsync(
            Arg.Any<ExperimentConversion>(),
            Arg.Any<CancellationToken>());
    }
}
