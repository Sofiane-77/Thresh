namespace Thresh.Core.Tests.Integration;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class IntegrationFactAttribute : FactAttribute
{
    private const string GateVariable = "THRESH_RUN_INTEGRATION_TESTS";

    public IntegrationFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "Integration test is Windows-only.";
            return;
        }

        var gate = Environment.GetEnvironmentVariable(GateVariable);
        if (!string.Equals(gate, "1", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(gate, "true", StringComparison.OrdinalIgnoreCase))
        {
            Skip = $"Integration tests are opt-in. Set {GateVariable}=1 to run.";
        }
    }
}
