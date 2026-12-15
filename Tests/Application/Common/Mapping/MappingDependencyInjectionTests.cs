using Application.Common.Mapping;
using Mapster;
using Microsoft.Extensions.DependencyInjection;

namespace Tests.Application.Common.Mapping;

public class MappingDependencyInjectionTests
{
    [Fact]
    public async Task AddApplicationMappings_WhenCalledConcurrently_DoesNotThrowAndRegistersGlobalConfig()
    {
        var tasks = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            for (var i = 0; i < 5; i++)
            {
                var services = new ServiceCollection();
                services.AddApplicationMappings();

                var descriptor = services.Single(d => d.ServiceType == typeof(TypeAdapterConfig));
                descriptor.ImplementationInstance.ShouldBeSameAs(TypeAdapterConfig.GlobalSettings);
            }
        })).ToArray();

        await Task.WhenAll(tasks);
    }
}
