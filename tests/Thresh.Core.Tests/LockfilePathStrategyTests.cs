using Thresh.Core;

namespace Thresh.Core.Tests;

public class LockfilePathStrategyTests
{
    [Fact]
    public void MacOs_known_install_candidates_include_primary_and_riot_bundle_paths()
    {
        var sut = new MacOsLockfilePathStrategy();

        var candidates = sut.GetKnownInstallCandidates().ToArray();

        Assert.Contains("/Applications/League of Legends.app/Contents/LoL/lockfile", candidates);
        Assert.Contains("/Applications/Riot Games/League of Legends.app/Contents/LoL/lockfile", candidates);
        Assert.Contains("/Applications/Riot Client/League of Legends.app/Contents/LoL/lockfile", candidates);
    }

    [Fact]
    public void MacOs_process_candidate_includes_app_bundle_lol_lockfile_path()
    {
        var sut = new MacOsLockfilePathStrategy();

        var candidates = sut.GetCandidatePathsFromProcessExecutable("/Applications/League of Legends.app/Contents/MacOS/LeagueClientUx").ToArray();

        Assert.Contains("/Applications/League of Legends.app/Contents/LoL/lockfile", candidates);
    }

    [Fact]
    public void MacOs_process_candidate_supports_nested_helper_executable_layouts()
    {
        var sut = new MacOsLockfilePathStrategy();

        var candidates = sut.GetCandidatePathsFromProcessExecutable("/Applications/League of Legends.app/Contents/Frameworks/LeagueClientUx Helper.app/Contents/MacOS/LeagueClientUx Helper").ToArray();

        Assert.Contains("/Applications/League of Legends.app/Contents/LoL/lockfile", candidates);
    }

    [Fact]
    public void Windows_known_install_candidates_include_riot_default_and_program_files_paths()
    {
        var sut = new WindowsLockfilePathStrategy("C:\\Program Files", "C:\\Program Files (x86)");

        var candidates = sut.GetKnownInstallCandidates().ToArray();

        Assert.Contains(@"C:\Riot Games\League of Legends\lockfile", candidates);
        Assert.Contains(Path.Combine("C:\\Program Files", "Riot Games", "League of Legends", "lockfile"), candidates);
        Assert.Contains(Path.Combine("C:\\Program Files (x86)", "Riot Games", "League of Legends", "lockfile"), candidates);
    }
}
