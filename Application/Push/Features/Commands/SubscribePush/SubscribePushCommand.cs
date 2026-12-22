using Application.Push.Features.Shared;

namespace Application.Push.Features.Commands.SubscribePush;

public sealed record SubscribePushCommand(string Endpoint, string P256dh, string Auth) : ICommand<Unit>;
