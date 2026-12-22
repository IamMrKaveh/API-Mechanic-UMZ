using Application.Experiment.Features.Shared;

namespace Application.Experiment.Features.Commands.ChangeExperimentStatus;

public sealed record ChangeExperimentStatusCommand(Guid Id, string Action) : ICommand<ExperimentDto>;
