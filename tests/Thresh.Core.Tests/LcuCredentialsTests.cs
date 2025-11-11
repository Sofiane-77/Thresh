using System.Text;

using Thresh.Abstractions;

namespace Thresh.Core.Tests;

public class LcuCredentialsTests
{
    [Fact]
    public void BaseAddress_uses_protocol_loopback_and_port()
    {
        var creds = new LcuCredentials(2999, "token", "https");

        Assert.Equal(new Uri("https://127.0.0.1:2999"), creds.BaseAddress);
    }

    [Fact]
    public void BasicAuthValue_encodes_riot_and_token()
    {
        var creds = new LcuCredentials(2999, "my-token");

        var decoded = Encoding.ASCII.GetString(Convert.FromBase64String(creds.BasicAuthValue));

        Assert.Equal("riot:my-token", decoded);
    }
}
