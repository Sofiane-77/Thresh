using System;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Thresh.Endpoints;

namespace Thresh.Samples.Console;

internal static partial class Demos
{
    public static async Task EndpointsAsync(IServiceProvider sp, CancellationToken ct)
    {
        var log = sp.GetRequiredService<ILoggerFactory>().CreateLogger("Demo.Endpoints");
        var summoner = sp.GetRequiredService<ILolSummonerApi>();
        var gameflow = sp.GetRequiredService<ILolGameflowApi>();
        var champSelect = sp.GetRequiredService<ILolChampSelectApi>();
        var lobby = sp.GetRequiredService<ILolLobbyApi>();
        var every = TimeSpan.FromSeconds(2);

        log.LogInformation("Polling typed endpoint APIs every {S}s. Press Ctrl+C to stop.", every.TotalSeconds);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var me = await summoner.GetCurrentAsync(ct);
                var phase = await gameflow.GetPhaseAsync(ct);
                var pickable = await champSelect.GetPickableChampionIdsAsync(ct);
                var currentLobby = await lobby.GetLobbyAsync(ct);

                log.LogInformation(
                    "Endpoints: summoner={Summoner} | phase={Phase} | pickable={PickableCount} | lobbyQueue={QueueId}",
                    me?.DisplayName ?? "(unknown)",
                    phase ?? "(unknown)",
                    pickable?.Count ?? 0,
                    currentLobby?.QueueId?.ToString() ?? "(none)");
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Endpoint calls failed (is the League Client running?)");
            }

            try { await Task.Delay(every, ct); } catch { break; }
        }
    }
}
