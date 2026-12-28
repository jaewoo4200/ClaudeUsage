using System.Text.Json;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Parsing;

/// <summary>Reads the claude.ai organization response and picks the account whose usage is shown.</summary>
public static class ClaudeOrganizationParser
{
    private const string ActiveOrganizationCookie = "lastActiveOrg=";
    private const string ChatCapability = "chat";

    /// <summary>
    /// Prefers the organization claude.ai last had open, then the first one that can chat, then
    /// the first one. Entries without an id are ignored.
    /// </summary>
    /// <param name="json">A list of organizations or a single one.</param>
    /// <param name="cookieHeader">The session's Cookie header. <c>lastActiveOrg</c> is optional.</param>
    /// <exception cref="JsonException">The response holds no organization.</exception>
    public static ClaudeOrganization Select(string json, string? cookieHeader)
    {
        var organizations = Parse(json);
        var activeId = ActiveOrganizationId(cookieHeader);
        return organizations.FirstOrDefault(organization => organization.Id == activeId)
            ?? organizations.FirstOrDefault(organization =>
                organization.Capabilities.Contains(ChatCapability, StringComparer.OrdinalIgnoreCase))
            ?? organizations.FirstOrDefault()
            ?? throw new JsonException("The Claude organization response does not contain a valid organization.");
    }

    private static ClaudeOrganization[] Parse(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        try
        {
            IEnumerable<JsonElement> elements = root.ValueKind == JsonValueKind.Array
                ? root.EnumerateArray()
                : [root];
            return [.. elements.Select(ReadOrganization).OfType<ClaudeOrganization>()];
        }
        catch (InvalidOperationException exception)
        {
            // Thrown for a text that holds half of a Unicode surrogate pair.
            throw new JsonException("The Claude organization response contains an unreadable text.", exception);
        }
    }

    private static string? ActiveOrganizationId(string? cookieHeader)
    {
        var cookie = cookieHeader?
            .Split(';', StringSplitOptions.TrimEntries)
            .FirstOrDefault(part => part.StartsWith(ActiveOrganizationCookie, StringComparison.Ordinal));
        return cookie?[ActiveOrganizationCookie.Length..];
    }

    private static ClaudeOrganization? ReadOrganization(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || element.ReadString("uuid") is not { } id
            || string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return new ClaudeOrganization(
            id,
            element.ReadString("name"),
            ReadCapabilities(element),
            element.ReadString("rate_limit_tier"));
    }

    private static IEnumerable<string> ReadCapabilities(JsonElement element) =>
        element.TryGetProperty("capabilities", out var capabilities)
        && capabilities.ValueKind == JsonValueKind.Array
            ? capabilities.EnumerateArray()
                .Where(capability => capability.ValueKind == JsonValueKind.String)
                .Select(capability => capability.GetString()!)
            : [];
}
