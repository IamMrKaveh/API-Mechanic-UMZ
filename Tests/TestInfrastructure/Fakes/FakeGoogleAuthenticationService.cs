using Application.Auth.Contracts;

namespace Tests.TestInfrastructure.Fakes;

public sealed class FakeGoogleAuthenticationService : IGoogleAuthenticationService
{
    public GoogleProfile? Profile { get; set; }

    public Task<GoogleProfile?> AuthenticateAsync(CancellationToken ct) =>
        Task.FromResult(Profile);
}
