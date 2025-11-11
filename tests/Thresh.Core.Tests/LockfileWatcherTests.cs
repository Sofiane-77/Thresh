using Thresh.Core;

namespace Thresh.Core.Tests;

[Collection("EnvVarSensitive")]
public class LockfileWatcherTests
{
    [Fact]
    public async Task GetCurrentAsync_rereads_lockfile_and_refreshes_credentials_when_file_changes()
    {
        var oldValue = Environment.GetEnvironmentVariable("LCU_LOCKFILE");
        var path = Path.Combine(Path.GetTempPath(), $"thresh-lockfile-{Guid.NewGuid():N}.txt");

        try
        {
            File.WriteAllText(path, "LeagueClientUx:1:2999:token-a:https");
            Environment.SetEnvironmentVariable("LCU_LOCKFILE", path);

            var watcher = new LockfileWatcher();
            var first = await watcher.GetCurrentAsync();

            File.WriteAllText(path, "LeagueClientUx:1:3001:token-b:https");
            var second = await watcher.GetCurrentAsync();

            Assert.Equal(2999, first.Port);
            Assert.Equal("token-a", first.Token);
            Assert.Equal(3001, second.Port);
            Assert.Equal("token-b", second.Token);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LCU_LOCKFILE", oldValue);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task GetCurrentAsync_uses_cached_path_after_env_override_is_removed()
    {
        var oldValue = Environment.GetEnvironmentVariable("LCU_LOCKFILE");
        var path = Path.Combine(Path.GetTempPath(), $"thresh-lockfile-{Guid.NewGuid():N}.txt");

        try
        {
            File.WriteAllText(path, "LeagueClientUx:1:2999:token-a:https");
            Environment.SetEnvironmentVariable("LCU_LOCKFILE", path);

            var watcher = new LockfileWatcher();
            _ = await watcher.GetCurrentAsync();

            Environment.SetEnvironmentVariable("LCU_LOCKFILE", null);
            File.WriteAllText(path, "LeagueClientUx:1:3002:token-c:https");

            var current = await watcher.GetCurrentAsync();

            Assert.Equal(3002, current.Port);
            Assert.Equal("token-c", current.Token);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LCU_LOCKFILE", oldValue);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task GetCurrentAsync_uses_known_install_candidates_from_strategy()
    {
        var path = Path.Combine(Path.GetTempPath(), $"thresh-lockfile-known-{Guid.NewGuid():N}.txt");

        try
        {
            await File.WriteAllTextAsync(path, "LeagueClientUx:1:4110:known-token:https");

            var watcher = new LockfileWatcher(
                new StubPathStrategy(knownCandidates: [path], processCandidates: []),
                new StubProcessExecutablePathSource([]));

            var creds = await watcher.GetCurrentAsync();

            Assert.Equal(4110, creds.Port);
            Assert.Equal("known-token", creds.Token);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task GetCurrentAsync_uses_process_candidates_from_strategy()
    {
        var path = Path.Combine(Path.GetTempPath(), $"thresh-lockfile-process-{Guid.NewGuid():N}.txt");

        try
        {
            await File.WriteAllTextAsync(path, "LeagueClientUx:1:4120:process-token:https");

            var watcher = new LockfileWatcher(
                new StubPathStrategy(knownCandidates: [], processCandidates: [path]),
                new StubProcessExecutablePathSource(["/Applications/League of Legends.app/Contents/MacOS/LeagueClientUx"]));

            var creds = await watcher.GetCurrentAsync();

            Assert.Equal(4120, creds.Port);
            Assert.Equal("process-token", creds.Token);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private sealed class StubPathStrategy(IEnumerable<string> knownCandidates, IEnumerable<string> processCandidates) : ILockfilePathStrategy
    {
        private readonly string[] _knownCandidates = knownCandidates.ToArray();
        private readonly string[] _processCandidates = processCandidates.ToArray();

        public IEnumerable<string> GetKnownInstallCandidates() => _knownCandidates;

        public IEnumerable<string> GetCandidatePathsFromProcessExecutable(string executablePath) => _processCandidates;
    }

    private sealed class StubProcessExecutablePathSource(IEnumerable<string> executablePaths) : IProcessExecutablePathSource
    {
        private readonly string[] _executablePaths = executablePaths.ToArray();

        public IEnumerable<string> EnumerateExecutablePaths(IEnumerable<string> processNames) => _executablePaths;
    }
}
