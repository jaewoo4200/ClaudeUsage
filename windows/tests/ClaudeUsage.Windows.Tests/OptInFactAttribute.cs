namespace ClaudeUsage.Windows.Tests;

/// <summary>A test that reads something installed on this PC. It runs only when asked for.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class OptInFactAttribute : FactAttribute
{
    public OptInFactAttribute(string variable)
    {
        if (Environment.GetEnvironmentVariable(variable) != "1")
        {
            Skip = $"Set {variable}=1 to run it.";
        }
    }
}
