using Application.Common.Events;
using SharedKernel.Exceptions;
using Domain.Experiment.Enums;
using Domain.Experiment.Services;
using Domain.Experiment.ValueObjects;
using ExperimentEntity = Domain.Experiment.Aggregates.Experiment;

namespace Tests.Domain.Experiment;

public class ExperimentTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    private static ExperimentEntity CreateExperiment(
        int trafficAllocation = 100,
        params (string Key, int Weight)[] variants)
    {
        var resolved = variants.Length == 0
            ? [ExperimentVariant.Create("control", 50), ExperimentVariant.Create("treatment", 50)]
            : variants.Select(v => ExperimentVariant.Create(v.Key, v.Weight)).ToList();

        return ExperimentEntity.Create(
            ExperimentKey.Create("checkout-layout"),
            "چیدمان صفحه پرداخت",
            null,
            resolved,
            trafficAllocation,
            "conversion",
            null,
            null,
            Now);
    }

    [Fact]
    public void Create_WeightsMustSumToHundred()
    {
        var variants = new[]
        {
            ExperimentVariant.Create("control", 60),
            ExperimentVariant.Create("treatment", 30)
        };

        Should.Throw<DomainException>(() => ExperimentEntity.Create(
            ExperimentKey.Create("bad-weights"),
            "آزمایش",
            null,
            variants,
            100,
            "conversion",
            null,
            null,
            Now));
    }

    [Fact]
    public void Create_RequiresAtLeastTwoVariants()
    {
        var variants = new[] { ExperimentVariant.Create("control", 100) };

        Should.Throw<DomainException>(() => ExperimentEntity.Create(
            ExperimentKey.Create("single-variant"),
            "آزمایش",
            null,
            variants,
            100,
            "conversion",
            null,
            null,
            Now));
    }

    [Fact]
    public void Create_RejectsDuplicateVariantKeys()
    {
        var variants = new[]
        {
            ExperimentVariant.Create("control", 50),
            ExperimentVariant.Create("control", 50)
        };

        Should.Throw<DomainException>(() => ExperimentEntity.Create(
            ExperimentKey.Create("duplicate-variants"),
            "آزمایش",
            null,
            variants,
            100,
            "conversion",
            null,
            null,
            Now));
    }

    [Fact]
    public void UpdateDetails_IsRejectedOnceRunning()
    {
        var experiment = CreateExperiment();
        experiment.Start(Now);

        Should.Throw<DomainException>(() => experiment.UpdateDetails(
            "نام جدید",
            null,
            [ExperimentVariant.Create("control", 50), ExperimentVariant.Create("treatment", 50)],
            100,
            "conversion",
            null,
            null,
            Now));
    }

    [Fact]
    public void Start_MovesDraftToRunningAndKeepsVariants()
    {
        var experiment = CreateExperiment();

        experiment.Start(Now);

        experiment.Status.ShouldBe(ExperimentStatus.Running);
        experiment.IsActive(Now).ShouldBeTrue();
        experiment.Variants.Count.ShouldBe(2);
    }

    [Fact]
    public void Pause_ThenStart_KeepsTheSameVariantSet()
    {
        var experiment = CreateExperiment();
        experiment.Start(Now);
        experiment.Pause(Now);

        experiment.Status.ShouldBe(ExperimentStatus.Paused);
        experiment.IsActive(Now).ShouldBeFalse();

        experiment.Start(Now);
        experiment.Status.ShouldBe(ExperimentStatus.Running);
    }

    [Fact]
    public void Complete_IsTerminalForStatusTransitions()
    {
        var experiment = CreateExperiment();
        experiment.Start(Now);
        experiment.Complete(Now);

        experiment.Status.ShouldBe(ExperimentStatus.Completed);
        Should.Throw<DomainException>(() => experiment.Start(Now));
    }

    [Fact]
    public void IsActive_RespectsTheWindow()
    {
        var experiment = ExperimentEntity.Create(
            ExperimentKey.Create("windowed"),
            "آزمایش",
            null,
            [ExperimentVariant.Create("control", 50), ExperimentVariant.Create("treatment", 50)],
            100,
            "conversion",
            Now.AddHours(1),
            Now.AddHours(2),
            Now);

        experiment.Start(Now);

        experiment.IsActive(Now).ShouldBeFalse();
        experiment.IsActive(Now.AddHours(1.5)).ShouldBeTrue();
        experiment.IsActive(Now.AddHours(3)).ShouldBeFalse();
    }

    [Fact]
    public void Assignment_IsDeterministicForTheSameSubject()
    {
        var experiment = CreateExperiment();

        var first = ExperimentAssignmentCalculator.ResolveVariant(experiment, "user:abc");
        var second = ExperimentAssignmentCalculator.ResolveVariant(experiment, "user:abc");

        first.ShouldNotBeNull();
        second.ShouldBe(first);
    }

    [Fact]
    public void Assignment_DistributionStaysWithinTwoPointsOfTheWeights()
    {
        var experiment = CreateExperiment(100, ("control", 70), ("treatment", 30));

        var counts = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["control"] = 0,
            ["treatment"] = 0
        };

        const int subjects = 10_000;

        for (var index = 0; index < subjects; index++)
        {
            var variant = ExperimentAssignmentCalculator.ResolveVariant(experiment, $"subject-{index}");
            variant.ShouldNotBeNull();
            counts[variant!]++;
        }

        var controlShare = counts["control"] * 100m / subjects;
        var treatmentShare = counts["treatment"] * 100m / subjects;

        Math.Abs(controlShare - 70m).ShouldBeLessThan(2m);
        Math.Abs(treatmentShare - 30m).ShouldBeLessThan(2m);
    }

    [Fact]
    public void Assignment_TrafficAllocationExcludesSubjects()
    {
        var experiment = CreateExperiment(10);

        var assigned = 0;
        const int subjects = 10_000;

        for (var index = 0; index < subjects; index++)
        {
            if (ExperimentAssignmentCalculator.ResolveVariant(experiment, $"subject-{index}") is not null)
                assigned++;
        }

        var share = assigned * 100m / subjects;
        Math.Abs(share - 10m).ShouldBeLessThan(2m);
    }

    [Fact]
    public void SubjectKey_PrefersUserOverGuestToken()
    {
        var userId = Guid.NewGuid();

        ExperimentAssignmentCalculator.BuildSubjectKey(userId, "guest-1")
            .ShouldBe($"user:{userId:N}");
        ExperimentAssignmentCalculator.BuildSubjectKey(null, "guest-1")
            .ShouldBe("guest:guest-1");
        ExperimentAssignmentCalculator.BuildSubjectKey(null, null).ShouldBeEmpty();
    }
}
