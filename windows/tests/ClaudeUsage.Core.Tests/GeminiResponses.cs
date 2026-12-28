using System.Text;
using System.Text.Json;

namespace ClaudeUsage.Core.Tests;

/// <summary>Made-up answers in the shapes seen in real ones. No account data or server text.</summary>
internal static class GeminiResponses
{
    private static readonly object[] UsagePath = ["viewer", "rpcs", "getUsageInfo"];

    public static object WeeklyUsage(double fraction = 0.31) => new
    {
        subscriptionTier = "TIER1",
        pools = new[] { new { poolType = "GXU_WEEKLY", percentageUsed = fraction } },
    };

    /// <param name="pools">Any JSON, also of a wrong shape.</param>
    /// <param name="tier">Google's name for the plan.</param>
    public static byte[] Usage(string pools, string tier = "TIER1") => Encoding.UTF8.GetBytes(
        ")]}'\n"
        + """[{"data":{"viewer":{"rpcs":{"getUsageInfo":{"subscriptionTier": """
        + "\"" + tier + "\",\"pools\":["
        + pools
        + "]}}}}}]");

    public static string Pool(string type, string fraction, string reset = "2026-11-25T00:22:00.000Z") =>
        $$$"""{"poolType":"{{{type}}}","percentageUsed":{{{fraction}}},"gxu":{"windowRefreshesAt":"{{{reset}}}"}}""";

    /// <summary>The usage query itself reports an error.</summary>
    public static byte[] WithError(object? usage = null, object? code = null, bool hasPath = true, object? path = null)
    {
        var error = new Dictionary<string, object?> { ["extensions"] = Status(code) };
        if (hasPath)
        {
            error["path"] = path ?? UsagePath;
        }

        return Envelope(usage, error);
    }

    /// <summary>The usage query is refused while another account query says "not signed in".</summary>
    public static byte[] Mixed(
        object? usage = null,
        object? usageCode = null,
        object? authCode = null,
        object? usagePath = null,
        object? authPath = null) => Envelope(
        usage,
        new { path = usagePath ?? UsagePath, extensions = Status(usageCode ?? 7) },
        new
        {
            path = authPath ?? new object[] { "viewer", "auxiliary", "rpcs", "lookup" },
            extensions = Status(authCode ?? 16),
        });

    private static object Status(object? code) => new { status = new { code = code ?? 16 } };

    private static byte[] Envelope(object? usage, params object[] errors) =>
        JsonSerializer.SerializeToUtf8Bytes(new[]
        {
            new
            {
                data = new { viewer = new { rpcs = new { getUsageInfo = usage } } },
                errors,
                path = Array.Empty<string>(),
            },
        });
}
