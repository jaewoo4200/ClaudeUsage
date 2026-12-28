using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Compares the connection and sign-in texts with the macOS table in this repository.</summary>
public sealed partial class ConnectionStringsTests
{
    /// <summary>Texts that name something Windows does not have, such as Keychain or Safari.</summary>
    private static readonly string[] WindowsWording =
    [
        "browser_access_denied", "browser_claude_privacy", "browser_gemini_privacy", "browser_session_consent",
        "gemini_keychain_read_error", "gemini_keychain_remove_error", "gemini_recovery_keychain",
        "gemini_session_consent", "login_email_hint", "login_keychain_error", "login_required",
        "login_session_privacy", "login_session_steps",
    ];

    [Fact]
    public void ConnectionTextsAreTheMacTextsExceptWhereWindowsDiffers()
    {
        var mac = MacTexts();
        Assert.True(mac.Count > 80, $"Only {mac.Count} texts were found in the macOS table.");

        var different = mac
            .Where(entry => !L10n.Contains(entry.Key)
                || L10n.T(entry.Key, AppLanguage.Korean) != entry.Value.Korean
                || L10n.T(entry.Key, AppLanguage.English) != entry.Value.English)
            .Select(entry => entry.Key)
            .Order(StringComparer.Ordinal);

        Assert.Equal(WindowsWording, different);
    }

    [Theory]
    [InlineData(AppLanguage.Korean)]
    [InlineData(AppLanguage.English)]
    public void WindowsTextsDoNotNameMacFeatures(AppLanguage language)
    {
        string[] macOnly = ["Keychain", "키체인", "Safari", "Safe Storage", "macOS", " Mac"];
        var keys = L10n.Keys.Where(key => ConnectionKey().IsMatch(key)).ToArray();

        Assert.NotEmpty(keys);
        Assert.All(keys, key => Assert.All(
            macOnly,
            word => Assert.DoesNotContain(word, L10n.T(key, language), StringComparison.OrdinalIgnoreCase)));
    }

    [Theory]
    [InlineData(AppLanguage.Korean, "Firefox: 개발자 도구 → 저장소 → 쿠키")]
    [InlineData(AppLanguage.English, "Firefox: Developer Tools → Storage → Cookies")]
    public void TheSessionStepsNameTheFirefoxMenusInTheLanguageOfTheApp(AppLanguage language, string step) =>
        Assert.Contains(step, L10n.T("login_session_steps", language).Split('\n'));

    private static Dictionary<string, (string Korean, string English)> MacTexts() =>
        MacEntry().Matches(File.ReadAllText(MacTable()))
            .Where(match => ConnectionKey().IsMatch(match.Groups["key"].Value))
            .ToDictionary(
                match => match.Groups["key"].Value,
                match => (Text(match.Groups["ko"].Value), Text(match.Groups["en"].Value)));

    /// <summary>Swift and JSON share the escapes the table uses. Placeholders are numbered on Windows.</summary>
    private static string Text(string literal)
    {
        var index = 0;
        return MacPlaceholder().Replace(
            JsonSerializer.Deserialize<string>(literal)!,
            _ => $"{{{index++}}}");
    }

    private static string MacTable()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var file = Path.Combine(folder.FullName, "Sources", "ClaudeUsage", "Services", "Localization.swift");
            if (File.Exists(file))
            {
                return file;
            }
        }

        throw new FileNotFoundException("The macOS text table is missing from the repository.");
    }

    [GeneratedRegex("^(gemini|browser|login|logged)_")]
    private static partial Regex ConnectionKey();

    [GeneratedRegex("%[@d]")]
    private static partial Regex MacPlaceholder();

    [GeneratedRegex("""
        "(?<key>\w+)":\s*\[\.ko:\s*(?<ko>"(?:[^"\\]|\\.)*"),\s*\.en:\s*(?<en>"(?:[^"\\]|\\.)*")\]
        """)]
    private static partial Regex MacEntry();
}
