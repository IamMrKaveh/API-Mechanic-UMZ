using Domain.Experiment.ValueObjects;

namespace Domain.Experiment.Events;

public sealed record ExperimentCreatedEvent(ExperimentId ExperimentId, string Key, DateTime OccurredAtUtc) : DomainEvent;

public sealed record ExperimentUpdatedEvent(ExperimentId ExperimentId, string Key, DateTime OccurredAtUtc) : DomainEvent;

public sealed record ExperimentStartedEvent(ExperimentId ExperimentId, string Key, DateTime OccurredAtUtc) : DomainEvent;

public sealed record ExperimentPausedEvent(ExperimentId ExperimentId, string Key, DateTime OccurredAtUtc) : DomainEvent;

public sealed record ExperimentCompletedEvent(ExperimentId ExperimentId, string Key, DateTime OccurredAtUtc) : DomainEvent;
