using Thresh.Abstractions;
using Thresh.Core;

namespace Thresh.Core.Tests;

public class LockfileParserTests
{
    [Theory]
    [InlineData("LeagueClientUx:12345:2999:secret:https", 2999, "secret", "https")]
    [InlineData("LeagueClientUx:77:5555:abc123:http", 5555, "abc123", "http")]
    public void TryParse_valid_line_returns_credentials(string line, int expectedPort, string expectedToken, string expectedProtocol)
    {
        var ok = LockfileParser.TryParse(line.AsSpan(), out var creds);

        Assert.True(ok);
        Assert.Equal(expectedPort, creds.Port);
        Assert.Equal(expectedToken, creds.Token);
        Assert.Equal(expectedProtocol, creds.Protocol);
    }

    [Theory]
    [InlineData("")]
    [InlineData("bad:line")]
    [InlineData("LeagueClientUx:12345:notanumber:secret:https")]
    [InlineData("LeagueClientUx:12345:2999:secret")]
    public void TryParse_invalid_line_returns_false(string line)
    {
        var ok = LockfileParser.TryParse(line.AsSpan(), out var _);

        Assert.False(ok);
    }

    [Fact]
    public void TryReadFile_reads_first_line_and_parses_credentials()
    {
        var temp = Path.GetTempFileName();
        try
        {
            File.WriteAllText(temp, "LeagueClientUx:12345:2999:secret:https\nignored");

            var ok = LockfileParser.TryReadFile(temp, out var creds);

            Assert.True(ok);
            Assert.Equal(new LcuCredentials(2999, "secret", "https"), creds);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    [Fact]
    public void TryReadFile_missing_file_returns_false()
    {
        var path = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.lockfile");

        var ok = LockfileParser.TryReadFile(path, out var _);

        Assert.False(ok);
    }
}
