namespace Application.Push.Features.Commands.UnsubscribePush;

public sealed record UnsubscribePushCommand(string Endpoint) : ICommand<Unit>;
