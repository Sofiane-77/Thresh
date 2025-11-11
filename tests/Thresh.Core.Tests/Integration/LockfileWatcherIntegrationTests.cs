using Thresh.Core;

namespace Thresh.Core.Tests.Integration;

[Collection("EnvVarSensitive")]
[Trait("Category", "Integration")]
public class LockfileWatcherIntegrationTests
{
    [IntegrationFact]
    public async Task GetCurrentAsync_reads_lockfile_while_writer_keeps_file_open()
    {
        var oldEnv = Environment.GetEnvironmentVariable("LCU_LOCKFILE");
        var path = Path.Combine(Path.GetTempPath(), $"thresh-lockfile-integration-{Guid.NewGuid():N}.txt");

        try
        {
            await using var fs = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite);
            await using var sw = new StreamWriter(fs);
            await sw.WriteLineAsync("LeagueClientUx:1234:4000:integration-token:https");
            await sw.FlushAsync();
            fs.Position = 0;

            Environment.SetEnvironmentVariable("LCU_LOCKFILE", path);

            var watcher = new LockfileWatcher();
            var creds = await watcher.GetCurrentAsync();

            Assert.Equal(4000, creds.Port);
            Assert.Equal("integration-token", creds.Token);
            Assert.Equal("https", creds.Protocol);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LCU_LOCKFILE", oldEnv);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [IntegrationFact]
    public async Task GetCurrentAsync_environment_override_takes_precedence_over_cached_path_at_runtime()
    {
        var oldEnv = Environment.GetEnvironmentVariable("LCU_LOCKFILE");
        var pathA = Path.Combine(Path.GetTempPath(), $"thresh-lockfile-a-{Guid.NewGuid():N}.txt");
        var pathB = Path.Combine(Path.GetTempPath(), $"thresh-lockfile-b-{Guid.NewGuid():N}.txt");

        try
        {
            await File.WriteAllTextAsync(pathA, "LeagueClientUx:1:4010:token-a:https");
            await File.WriteAllTextAsync(pathB, "LeagueClientUx:1:4020:token-b:https");

            var watcher = new LockfileWatcher();

            Environment.SetEnvironmentVariable("LCU_LOCKFILE", pathA);
            var first = await watcher.GetCurrentAsync();

            Environment.SetEnvironmentVariable("LCU_LOCKFILE", pathB);
            var second = await watcher.GetCurrentAsync();

            Assert.Equal(4010, first.Port);
            Assert.Equal("token-a", first.Token);
            Assert.Equal(4020, second.Port);
            Assert.Equal("token-b", second.Token);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LCU_LOCKFILE", oldEnv);
            if (File.Exists(pathA)) File.Delete(pathA);
            if (File.Exists(pathB)) File.Delete(pathB);
        }
    }
}
