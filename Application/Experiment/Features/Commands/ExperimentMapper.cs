using Application.Experiment.Features.Shared;
using ExperimentEntity = Domain.Experiment.Aggregates.Experiment;

namespace Application.Experiment.Features.Commands;

public static class ExperimentMapper
{
    public static ExperimentDto ToDto(ExperimentEntity experiment) => new()
    {
        Id = experiment.Id.Value,
        Key = experiment.Key.Value,
        Name = experiment.Name,
        Description = experiment.Description,
        Status = experiment.Status.ToString(),
        TrafficAllocation = experiment.TrafficAllocation,
        PrimaryMetric = experiment.PrimaryMetric,
        StartAt = experiment.StartAt,
        EndAt = experiment.EndAt,
        CreatedAt = experiment.CreatedAt,
        Variants = experiment.Variants
            .Select(v => new ExperimentVariantDto { Key = v.Key, Weight = v.Weight })
            .ToList()
    };
}
