using System.Diagnostics;

namespace Thresh.Core;

internal interface IProcessExecutablePathSource
{
    IEnumerable<string> EnumerateExecutablePaths(IEnumerable<string> processNames);
}

internal sealed class RuntimeProcessExecutablePathSource : IProcessExecutablePathSource
{
    public IEnumerable<string> EnumerateExecutablePaths(IEnumerable<string> processNames)
    {
        var allowed = new HashSet<string>(processNames, StringComparer.OrdinalIgnoreCase);
        var executablePaths = new List<string>();

        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (!allowed.Contains(process.ProcessName))
                {
                    continue;
                }

                var executablePath = TryGetExecutablePath(process);
                if (!string.IsNullOrWhiteSpace(executablePath))
                {
                    executablePaths.Add(executablePath);
                }
            }
            catch
            {
                // Access denied on some processes/modules: ignore and continue.
            }
            finally
            {
                try { process.Dispose(); } catch { /* ignore */ }
            }
        }

        return executablePaths;
    }

    private static string? TryGetExecutablePath(Process process)
    {
        try
        {
            var mainModulePath = process.MainModule?.FileName;
            if (!string.IsNullOrWhiteSpace(mainModulePath))
            {
                return mainModulePath;
            }
        }
        catch
        {
            // Fall through to StartInfo path, which can be available when MainModule is restricted.
        }

        try
        {
            var startInfoPath = process.StartInfo?.FileName;
            return string.IsNullOrWhiteSpace(startInfoPath) ? null : startInfoPath;
        }
        catch
        {
            return null;
        }
    }
}

internal interface ILockfilePathStrategy
{
    IEnumerable<string> GetKnownInstallCandidates();

    IEnumerable<string> GetCandidatePathsFromProcessExecutable(string executablePath);
}

internal static class LockfilePathStrategyFactory
{
    public static ILockfilePathStrategy CreateCurrent()
    {
        if (OperatingSystem.IsWindows())
        {
            return new WindowsLockfilePathStrategy(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
        }

        if (OperatingSystem.IsMacOS())
        {
            return new MacOsLockfilePathStrategy();
        }

        if (OperatingSystem.IsLinux())
        {
            return new LinuxLockfilePathStrategy(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        }

        return new FallbackLockfilePathStrategy();
    }
}

internal abstract class LockfilePathStrategyBase : ILockfilePathStrategy
{
    public abstract IEnumerable<string> GetKnownInstallCandidates();

    public virtual IEnumerable<string> GetCandidatePathsFromProcessExecutable(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            yield break;
        }

        var directory = Path.GetDirectoryName(executablePath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            yield break;
        }

        yield return Path.Combine(directory, "lockfile");
    }
}

internal sealed class WindowsLockfilePathStrategy(string? programFiles, string? programFilesX86) : LockfilePathStrategyBase
{
    private readonly string? _programFiles = programFiles;
    private readonly string? _programFilesX86 = programFilesX86;

    public override IEnumerable<string> GetKnownInstallCandidates()
    {
        yield return @"C:\Riot Games\League of Legends\lockfile";

        if (!string.IsNullOrWhiteSpace(_programFiles))
        {
            yield return Path.Combine(_programFiles, "Riot Games", "League of Legends", "lockfile");
        }

        if (!string.IsNullOrWhiteSpace(_programFilesX86))
        {
            yield return Path.Combine(_programFilesX86, "Riot Games", "League of Legends", "lockfile");
        }
    }
}

internal sealed class MacOsLockfilePathStrategy : LockfilePathStrategyBase
{
    private const string PrimaryBundleLockfile = "/Applications/League of Legends.app/Contents/LoL/lockfile";
    private const string RiotBundleLockfile = "/Applications/Riot Games/League of Legends.app/Contents/LoL/lockfile";
    private const string RiotClientBundleLockfile = "/Applications/Riot Client/League of Legends.app/Contents/LoL/lockfile";

    public override IEnumerable<string> GetKnownInstallCandidates()
    {
        yield return PrimaryBundleLockfile;
        yield return RiotBundleLockfile;
        yield return RiotClientBundleLockfile;
    }

    public override IEnumerable<string> GetCandidatePathsFromProcessExecutable(string executablePath)
    {
        var normalizedExecutable = NormalizeMacPath(executablePath);
        if (string.IsNullOrWhiteSpace(normalizedExecutable))
        {
            yield break;
        }

        var directory = GetDirectoryNameUnix(normalizedExecutable);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            yield return CombineUnix(directory, "lockfile");
        }

        var appContentsDirectory = TryGetAppContentsDirectory(normalizedExecutable);
        if (!string.IsNullOrWhiteSpace(appContentsDirectory))
        {
            yield return CombineUnix(appContentsDirectory, "LoL", "lockfile");
        }

        if (string.IsNullOrWhiteSpace(directory))
        {
            yield break;
        }

        var parent = GetDirectoryNameUnix(directory);
        if (string.IsNullOrWhiteSpace(parent))
        {
            yield break;
        }

        yield return CombineUnix(parent, "LoL", "lockfile");

        var grandParent = GetDirectoryNameUnix(parent);
        if (!string.IsNullOrWhiteSpace(grandParent))
        {
            yield return CombineUnix(grandParent, "LoL", "lockfile");
        }
    }

    private static string? TryGetAppContentsDirectory(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return null;
        }

        var normalized = NormalizeMacPath(executablePath);
        const string marker = ".app/Contents/";
        var markerIndex = normalized.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
        {
            return null;
        }

        var appRoot = normalized[..(markerIndex + ".app".Length)];
        return CombineUnix(appRoot, "Contents");
    }

    private static string NormalizeMacPath(string path)
        => string.IsNullOrWhiteSpace(path) ? string.Empty : path.Replace('\\', '/');

    private static string? GetDirectoryNameUnix(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var normalized = NormalizeMacPath(path).TrimEnd('/');
        var lastSlash = normalized.LastIndexOf('/');
        if (lastSlash <= 0)
        {
            return lastSlash == 0 ? "/" : null;
        }

        return normalized[..lastSlash];
    }

    private static string CombineUnix(string first, params string[] rest)
    {
        var current = NormalizeMacPath(first).TrimEnd('/');
        foreach (var segment in rest)
        {
            if (string.IsNullOrWhiteSpace(segment))
            {
                continue;
            }

            var trimmed = NormalizeMacPath(segment).Trim('/');
            if (trimmed.Length == 0)
            {
                continue;
            }

            current = current.Length == 0 ? "/" + trimmed : current + "/" + trimmed;
        }

        return current;
    }
}

internal sealed class LinuxLockfilePathStrategy(string? userHome) : LockfilePathStrategyBase
{
    private readonly string? _userHome = userHome;

    public override IEnumerable<string> GetKnownInstallCandidates()
    {
        if (string.IsNullOrWhiteSpace(_userHome))
        {
            yield break;
        }

        // Common Wine path (may vary by setup; users can set LCU_LOCKFILE if needed)
        yield return Path.Combine(_userHome, ".wine", "drive_c", "Riot Games", "League of Legends", "lockfile");
    }
}

internal sealed class FallbackLockfilePathStrategy : LockfilePathStrategyBase
{
    public override IEnumerable<string> GetKnownInstallCandidates()
    {
        yield break;
    }
}
