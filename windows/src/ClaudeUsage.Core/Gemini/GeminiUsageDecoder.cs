using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Gemini;

/// <summary>Reads the answer to the usage query. A wrong type anywhere in the data is an error.</summary>
public static partial class GeminiUsageDecoder
{
    /// <summary>Google puts this in front of JSON so that it cannot run as a script.</summary>
    private const string ScriptGuard = ")]}'";
    private const string FiveHourPool = "GXU_FIVE_HOURLY";
    private const string WeeklyPool = "GXU_WEEKLY";
    private const double FullPercent = 100;

    private static readonly UTF8Encoding StrictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    private static readonly JsonDocumentOptions DocumentOptions = new() { MaxDepth = 512 };

    /// <exception cref="GeminiUsageException">There are no usage limits to show, and why.</exception>
    public static GeminiUsageData Decode(ReadOnlySpan<byte> response)
    {
        var text = ReadText(response);
        if (text.StartsWith('<'))
        {
            // A web page can be a challenge or an outage, so it does not prove a sign-out.
            throw Failure(GeminiUsageError.RequestRejected);
        }

        return ReadUsage(ReadEnvelopes(text));
    }

    private static string ReadText(ReadOnlySpan<byte> response)
    {
        string text;
        try
        {
            text = StrictUtf8.GetString(response).Trim();
        }
        catch (DecoderFallbackException)
        {
            throw Failure(GeminiUsageError.ResponseChanged);
        }

        return text.StartsWith(ScriptGuard, StringComparison.Ordinal)
            ? text[ScriptGuard.Length..].Trim()
            : text;
    }

    private static Envelope[] ReadEnvelopes(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text, DocumentOptions);
            Require(document.RootElement, JsonValueKind.Array);
            return [.. document.RootElement.EnumerateArray().Select(ReadEnvelope)];
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // JsonElement reports text with a broken escape as an invalid operation.
            throw Failure(GeminiUsageError.ResponseChanged);
        }
    }

    private static GeminiUsageData ReadUsage(Envelope[] envelopes)
    {
        var envelope = Array.Find(envelopes, candidate => candidate.HasViewer);
        if (envelope is null)
        {
            throw Failure(envelopes.Any(candidate => candidate.HasExpiredSession)
                ? GeminiUsageError.AuthExpired
                : GeminiUsageError.ResponseChanged);
        }

        if (envelope.Viewer is not { } viewer)
        {
            throw Failure(GeminiUsageError.AuthExpired);
        }

        if (viewer.Pools is not { } pools)
        {
            // Google answers 200 with a viewer even when only the usage part is signed out.
            throw Failure(envelope.HasExpiredSession
                ? GeminiUsageError.AuthExpired
                : GeminiUsageError.ResponseChanged);
        }

        var fiveHour = Array.Find(pools, pool => pool.Type == FiveHourPool)?.Window;
        var weekly = Array.Find(pools, pool => pool.Type == WeeklyPool)?.Window;
        return fiveHour is null && weekly is null
            ? throw Failure(GeminiUsageError.NoLimits)
            : new GeminiUsageData(fiveHour, weekly, viewer.SubscriptionTier);
    }

    private static Envelope ReadEnvelope(JsonElement element)
    {
        Require(element, JsonValueKind.Object);
        var hasExpiredSession = GeminiResponseError.ShowExpiredSession(GeminiResponseError.ReadAll(element));
        return Optional(element, "data", JsonValueKind.Object) is { } data
            && data.TryGetProperty("viewer", out _)
                ? new Envelope(HasViewer: true, ReadViewer(data), hasExpiredSession)
                : new Envelope(HasViewer: false, Viewer: null, hasExpiredSession);
    }

    private static Viewer? ReadViewer(JsonElement data)
    {
        if (Optional(data, "viewer", JsonValueKind.Object) is not { } viewer)
        {
            return null;
        }

        var usage = Optional(viewer, "rpcs", JsonValueKind.Object) is { } rpcs
            ? Optional(rpcs, "getUsageInfo", JsonValueKind.Object)
            : null;
        return usage is { } info
            ? new Viewer(
                Optional(info, "pools", JsonValueKind.Array) is { } pools
                    ? [.. pools.EnumerateArray().Select(ReadPool)]
                    : null,
                Optional(info, "subscriptionTier", JsonValueKind.String)?.GetString())
            : new Viewer(Pools: null, SubscriptionTier: null);
    }

    private static Pool ReadPool(JsonElement element)
    {
        Require(element, JsonValueKind.Object);
        var type = Optional(element, "poolType", JsonValueKind.String)?.GetString();
        var fraction = Optional(element, "percentageUsed", JsonValueKind.Number)?.GetDouble();
        var refresh = Optional(element, "gxu", JsonValueKind.Object) is { } gxu
            ? Optional(gxu, "windowRefreshesAt", JsonValueKind.String)?.GetString()
            : null;

        // The value is the used fraction: 0.24 means 24% used.
        return new Pool(
            type,
            fraction is { } used && double.IsFinite(used) && used >= 0
                ? new GeminiUsageWindow(Math.Min(FullPercent, used * FullPercent), ParseTime(refresh))
                : null);
    }

    private static DateTimeOffset? ParseTime(string? text) =>
        text is not null
        && InternetTime().IsMatch(text)
        && DateTimeOffset.TryParse(
            text,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var time)
            ? time
            : null;

    /// <summary>Null when the field is absent or null.</summary>
    private static JsonElement? Optional(JsonElement parent, string name, JsonValueKind kind)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        Require(value, kind);
        return value;
    }

    private static void Require(JsonElement element, JsonValueKind kind)
    {
        if (element.ValueKind != kind)
        {
            throw Failure(GeminiUsageError.ResponseChanged);
        }
    }

    private static GeminiUsageException Failure(GeminiUsageError error) => new(error);

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?(Z|[+-]\d{2}:?\d{2})$", RegexOptions.CultureInvariant)]
    private static partial Regex InternetTime();

    /// <param name="HasViewer">True even when the viewer is null, which means signed out.</param>
    /// <param name="Viewer">The signed-in account's part of the answer.</param>
    /// <param name="HasExpiredSession">The errors beside the data say the session is over.</param>
    private sealed record Envelope(bool HasViewer, Viewer? Viewer, bool HasExpiredSession);

    private sealed record Viewer(Pool[]? Pools, string? SubscriptionTier);

    private sealed record Pool(string? Type, GeminiUsageWindow? Window);
}
