using System.Diagnostics;
using Thresh.Abstractions;

namespace Thresh.Core;

/// <summary>
/// Resolves the current League Client (LCU) credentials by locating and parsing the lockfile.
/// Strategy:
///  1) Honors the LCU_LOCKFILE environment variable (absolute path).
///  2) Uses a cached path if previously found and still readable (fast path).
///  3) Falls back to process scanning and known install locations.
///  4) Performs a short active wait to handle client startup.
/// Notes:
///  - We only cache the lockfile *path*, not the token/port, because the file content can change between runs.
///    The file is re-read every time to pick up fresh credentials.
///  - Linux (Wine) users can still set LCU_LOCKFILE explicitly; we also try a common Wine path.
/// </summary>
public sealed class LockfileWatcher : ILockfileWatcher
{
    private const string LcuLockfileEnvironmentVariable = "LCU_LOCKFILE";
    private static readonly string[] CandidateProcessNames =
    [
        "LeagueClientUx",
        "LeagueClientUx.exe",
        "LeagueClientUx Helper",
        "LeagueClientUx Helper (Renderer)",
        "LeagueClient",
        "League of Legends",
        "RiotClientServices"
    ];

    private readonly ILockfilePathStrategy _pathStrategy;
    private readonly IProcessExecutablePathSource _processExecutablePathSource;

    private string? _cachedLockfilePath; // path cache to avoid repeated process scans

    public LockfileWatcher()
        : this(LockfilePathStrategyFactory.CreateCurrent(), new RuntimeProcessExecutablePathSource())
    {
    }

    internal LockfileWatcher(ILockfilePathStrategy pathStrategy, IProcessExecutablePathSource processExecutablePathSource)
    {
        _pathStrategy = pathStrategy;
        _processExecutablePathSource = processExecutablePathSource;
    }

    public async Task<LcuCredentials> GetCurrentAsync(CancellationToken ct = default)
    {
        // 1) Explicit override via environment takes precedence over any cache
        var envPath = Environment.GetEnvironmentVariable(LcuLockfileEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(envPath) && File.Exists(envPath))
        {
            if (TryReadCredentials(envPath, out var creds))
            {
                _cachedLockfilePath = envPath;
                return creds;
            }
        }

        // 2) Fast path: try previously found path first
        var cached = _cachedLockfilePath;
        if (!string.IsNullOrEmpty(cached) && File.Exists(cached))
        {
            if (TryReadCredentials(cached, out var creds))
            {
                return creds;
            }
            // If reading fails (client restarted/moved), clear cache and continue resolution
            _cachedLockfilePath = null;
        }

        // 3) Try to infer from running processes
        foreach (var path in FindCandidatePathsFromProcesses())
        {
            if (TryReadCredentials(path, out var creds))
            {
                _cachedLockfilePath = path;
                return creds;
            }
        }

        // 4) Try known install locations (when process hasn't started yet)
        foreach (var path in _pathStrategy.GetKnownInstallCandidates())
        {
            if (TryReadCredentials(path, out var creds))
            {
                _cachedLockfilePath = path;
                return creds;
            }
        }

        // 5) Short active wait (improves UX during client startup)
        var delay = TimeSpan.FromMilliseconds(250);
        for (var i = 0; i < 20 && !ct.IsCancellationRequested; i++)
        {
            foreach (var path in FindCandidatePathsFromProcesses())
            {
                if (TryReadCredentials(path, out var creds))
                {
                    _cachedLockfilePath = path;
                    return creds;
                }
            }

            await Task.Delay(delay, ct);
        }

        throw new InvalidOperationException(
            "LCU lockfile not found. Start the League Client or set LCU_LOCKFILE to the lockfile path.");
    }

    private bool TryReadCredentials(string path, out LcuCredentials credentials)
    {
        credentials = default!;
        return File.Exists(path) && LockfileParser.TryReadFile(path, out credentials);
    }

    private IEnumerable<string> FindCandidatePathsFromProcesses()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var executablePath in _processExecutablePathSource.EnumerateExecutablePaths(CandidateProcessNames))
        {
            foreach (var candidatePath in _pathStrategy.GetCandidatePathsFromProcessExecutable(executablePath))
            {
                if (!seen.Add(candidatePath))
                {
                    continue;
                }

                if (!File.Exists(candidatePath))
                {
                    continue;
                }

                yield return candidatePath;
            }
        }
    }
}
