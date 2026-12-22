using Domain.Experiment.Enums;
using Domain.Experiment.Events;
using Domain.Experiment.ValueObjects;

namespace Domain.Experiment.Aggregates;

public sealed class Experiment : AggregateRoot<ExperimentId>
{
    private readonly List<ExperimentVariant> _variants = [];

    private Experiment()
    { }

    public ExperimentKey Key { get; private set; } = default!;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public ExperimentStatus Status { get; private set; }
    public int TrafficAllocation { get; private set; }
    public string PrimaryMetric { get; private set; } = string.Empty;
    public DateTime? StartAt { get; private set; }
    public DateTime? EndAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyList<ExperimentVariant> Variants => _variants.AsReadOnly();

    public bool IsActive(DateTime now) =>
        Status == ExperimentStatus.Running
        && (StartAt is null || StartAt <= now)
        && (EndAt is null || EndAt > now);

    public static Experiment Create(
        ExperimentKey key,
        string name,
        string? description,
        IReadOnlyCollection<ExperimentVariant> variants,
        int trafficAllocation,
        string primaryMetric,
        DateTime? startAt,
        DateTime? endAt,
        DateTime now)
    {
        Guard.Against.Null(key, nameof(key));

        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("نام آزمایش الزامی است.");

        if (string.IsNullOrWhiteSpace(primaryMetric))
            throw new DomainException("معیار اصلی آزمایش الزامی است.");

        if (trafficAllocation is < 1 or > 100)
            throw new DomainException("سهم ترافیک باید بین ۱ تا ۱۰۰ درصد باشد.");

        if (startAt is not null && endAt is not null && endAt <= startAt)
            throw new DomainException("تاریخ پایان باید بعد از تاریخ شروع باشد.");

        var experiment = new Experiment
        {
            Id = ExperimentId.NewId(),
            Key = key,
            Name = name.Trim(),
            Description = description?.Trim(),
            Status = ExperimentStatus.Draft,
            TrafficAllocation = trafficAllocation,
            PrimaryMetric = primaryMetric.Trim(),
            StartAt = startAt,
            EndAt = endAt,
            CreatedAt = now,
            UpdatedAt = now
        };

        experiment.ReplaceVariants(variants);
        experiment.RaiseDomainEvent(new ExperimentCreatedEvent(experiment.Id, experiment.Key.Value, now));

        return experiment;
    }

    public void UpdateDetails(
        string name,
        string? description,
        IReadOnlyCollection<ExperimentVariant> variants,
        int trafficAllocation,
        string primaryMetric,
        DateTime? startAt,
        DateTime? endAt,
        DateTime now)
    {
        if (Status != ExperimentStatus.Draft)
            throw new DomainException("فقط آزمایش در وضعیت پیش‌نویس قابل ویرایش است.");

        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("نام آزمایش الزامی است.");

        if (string.IsNullOrWhiteSpace(primaryMetric))
            throw new DomainException("معیار اصلی آزمایش الزامی است.");

        if (trafficAllocation is < 1 or > 100)
            throw new DomainException("سهم ترافیک باید بین ۱ تا ۱۰۰ درصد باشد.");

        if (startAt is not null && endAt is not null && endAt <= startAt)
            throw new DomainException("تاریخ پایان باید بعد از تاریخ شروع باشد.");

        Name = name.Trim();
        Description = description?.Trim();
        TrafficAllocation = trafficAllocation;
        PrimaryMetric = primaryMetric.Trim();
        StartAt = startAt;
        EndAt = endAt;
        UpdatedAt = now;

        ReplaceVariants(variants);
        RaiseDomainEvent(new ExperimentUpdatedEvent(Id, Key.Value, now));
    }

    public void Start(DateTime now)
    {
        if (Status is not (ExperimentStatus.Draft or ExperimentStatus.Paused))
            throw new DomainException("فقط آزمایش پیش‌نویس یا متوقف‌شده قابل شروع است.");

        if (_variants.Count < 2)
            throw new DomainException("آزمایش حداقل به دو واریانت نیاز دارد.");

        Status = ExperimentStatus.Running;
        StartAt ??= now;
        UpdatedAt = now;

        RaiseDomainEvent(new ExperimentStartedEvent(Id, Key.Value, now));
    }

    public void Pause(DateTime now)
    {
        if (Status != ExperimentStatus.Running)
            throw new DomainException("فقط آزمایش در حال اجرا قابل توقف است.");

        Status = ExperimentStatus.Paused;
        UpdatedAt = now;

        RaiseDomainEvent(new ExperimentPausedEvent(Id, Key.Value, now));
    }

    public void Complete(DateTime now)
    {
        if (Status is not (ExperimentStatus.Running or ExperimentStatus.Paused))
            throw new DomainException("فقط آزمایش در حال اجرا یا متوقف‌شده قابل پایان است.");

        Status = ExperimentStatus.Completed;
        EndAt ??= now;
        UpdatedAt = now;

        RaiseDomainEvent(new ExperimentCompletedEvent(Id, Key.Value, now));
    }

    private void ReplaceVariants(IReadOnlyCollection<ExperimentVariant> variants)
    {
        if (variants is null || variants.Count < 2)
            throw new DomainException("آزمایش حداقل به دو واریانت نیاز دارد.");

        var duplicates = variants
            .GroupBy(v => v.Key, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();

        if (duplicates.Count > 0)
            throw new DomainException($"کلید واریانت تکراری است: {string.Join(", ", duplicates)}.");

        if (variants.Sum(v => v.Weight) != 100)
            throw new DomainException("مجموع وزن واریانت‌ها باید دقیقاً ۱۰۰ باشد.");

        _variants.Clear();
        _variants.AddRange(variants);
    }
}
