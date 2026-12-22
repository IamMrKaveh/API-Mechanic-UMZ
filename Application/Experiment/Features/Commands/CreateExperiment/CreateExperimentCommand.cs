using Application.Experiment.Features.Shared;

namespace Application.Experiment.Features.Commands.CreateExperiment;

public sealed record ExperimentVariantInput(string Key, int Weight);

public sealed record CreateExperimentCommand(
    string Key,
    string Name,
    string? Description,
    IReadOnlyList<ExperimentVariantInput> Variants,
    int TrafficAllocation,
    string PrimaryMetric,
    DateTime? StartAt,
    DateTime? EndAt) : ICommand<ExperimentDto>;
