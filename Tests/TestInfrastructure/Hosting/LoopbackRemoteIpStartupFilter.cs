using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Tests.TestInfrastructure.Hosting;

public sealed class LoopbackRemoteIpStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
        app =>
        {
            app.Use(async (context, nextDelegate) =>
            {
                context.Connection.RemoteIpAddress = System.Net.IPAddress.Loopback;
                await nextDelegate();
            });
            next(app);
        };
}
