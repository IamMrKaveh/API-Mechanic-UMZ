using Application.Experiment.Features.Shared;
using Application.Experiment.Features.Commands.CreateExperiment;

namespace Application.Experiment.Features.Commands.UpdateExperiment;

public sealed record UpdateExperimentCommand(
    Guid Id,
    string Name,
    string? Description,
    IReadOnlyList<ExperimentVariantInput> Variants,
    int TrafficAllocation,
    string PrimaryMetric,
    DateTime? StartAt,
    DateTime? EndAt) : ICommand<ExperimentDto>;
