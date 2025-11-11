using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Thresh.Abstractions;
using Thresh.Extensions;

using Xunit;

namespace Thresh.Core.Tests;

public class SmokeTests
{
    [Fact]
    public void ServiceProvider_resolves_LcuHttpClient()
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddThresh();

        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<ILcuHttpClient>();
        Assert.NotNull(client);
    }

    [Fact]
    public void AddThresh_applies_user_options_configuration()
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddThresh(o =>
            {
                o.HttpTimeout = TimeSpan.FromSeconds(3);
                o.MaxRetryAttempts = 7;
            });

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<ThreshOptions>>().Value;

        Assert.Equal(TimeSpan.FromSeconds(3), options.HttpTimeout);
        Assert.Equal(7, options.MaxRetryAttempts);
    }
}
