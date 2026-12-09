using Infrastructure.Persistence.Interceptors;
using Infrastructure.Persistence.Outbox;
using Microsoft.Extensions.Logging.Abstractions;
using DateTimeProvider = Infrastructure.Common.Services.DateTimeProvider;

namespace Infrastructure.Persistence.Context;

public sealed class DBContextFactory : IDesignTimeDbContextFactory<DBContext>
{
    public DBContext CreateDbContext(string[] args)
    {
        var environmentName =
            Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? "Development";

        var basePath = Directory.GetCurrentDirectory();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile($"appsettings.{environmentName}.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("MigrationConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Connection string 'MigrationConnection' was not found.");

        var optionsBuilder = new DbContextOptionsBuilder<DBContext>();
        optionsBuilder.UseNpgsql(connectionString, npgsqlOptions =>
        {
            npgsqlOptions.EnableRetryOnFailure(
                maxRetryCount: 3,
                maxRetryDelay: TimeSpan.FromSeconds(5),
                errorCodesToAdd: null);
        });

        var dateTimeProvider = new DateTimeProvider();
        var outboxEventTypeRegistry = new OutboxEventTypeRegistry();

        return new DBContext(
            optionsBuilder.Options,
            new AuditableEntityInterceptor(dateTimeProvider),
            new DomainEventInterceptor(outboxEventTypeRegistry, NullLogger<DomainEventInterceptor>.Instance));
    }
}