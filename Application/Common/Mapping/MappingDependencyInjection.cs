namespace Application.Common.Mapping;

public static class MappingDependencyInjection
{
    // TypeAdapterConfig.GlobalSettings is process-global mutable state and
    // Mapster's Scan/Compile are not thread-safe; serialize them so parallel
    // container builds cannot corrupt each other's compilation.
    private static readonly object SyncRoot = new();

    public static IServiceCollection AddApplicationMappings(this IServiceCollection services)
    {
        var config = TypeAdapterConfig.GlobalSettings;

        lock (SyncRoot)
        {
            config.Scan(Assembly.GetExecutingAssembly());
            config.Compile();
        }

        services.AddSingleton(config);

        return services;
    }
}