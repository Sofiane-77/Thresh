using Microsoft.Extensions.DependencyInjection;

namespace Thresh.Endpoints;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddThreshEndpoints(this IServiceCollection services)
    {
        services.AddSingleton<ILolSummonerApi, LolSummonerApi>();
        services.AddSingleton<ILolGameflowApi, LolGameflowApi>();
        services.AddSingleton<ILolChampSelectApi, LolChampSelectApi>();
        services.AddSingleton<ILolLobbyApi, LolLobbyApi>();
        return services;
    }
}
