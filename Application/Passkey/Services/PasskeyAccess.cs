namespace Application.Passkey.Services;

public static class PasskeyAccess
{
    public static bool IsRecentlyAuthenticated(DateTime? authenticatedAt, DateTime now, int windowMinutes)
        => authenticatedAt.HasValue
           && now - authenticatedAt.Value <= TimeSpan.FromMinutes(windowMinutes)
           && authenticatedAt.Value <= now.AddMinutes(1);
}
