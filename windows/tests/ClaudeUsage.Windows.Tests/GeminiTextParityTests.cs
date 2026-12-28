using System.IO;
using System.Text.RegularExpressions;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Compares the Gemini texts with the macOS table in this repository.</summary>
public sealed partial class GeminiTextParityTests
{
    /// <summary>These name the Keychain, which Windows does not have.</summary>
    private static readonly string[] WindowsWording =
    [
        "gemini_keychain_read_error",
        "gemini_keychain_remove_error",
        "gemini_recovery_keychain",
        "gemini_session_consent",
    ];

    [Fact]
    public void GeminiTextsEqualTheMacVersionExceptWhereWindowsNeedsOtherWords()
    {
        var rows = MacRow().Matches(File.ReadAllText(MacTablePath()));
        Assert.True(rows.Count >= 40, $"Only {rows.Count} Gemini texts were found.");

        var different = rows
            .Where(row => L10n.T(row.Groups["key"].Value, AppLanguage.Korean) != Text(row.Groups["ko"].Value)
                || L10n.T(row.Groups["key"].Value, AppLanguage.English) != Text(row.Groups["en"].Value))
            .Select(row => row.Groups["key"].Value)
            .Order(StringComparer.Ordinal);

        Assert.Equal(WindowsWording, different);
    }

    [Fact]
    public void TheWindowsWordingDoesNotMentionTheKeychain() =>
        Assert.All(WindowsWording, key =>
        {
            Assert.DoesNotContain("Keychain", L10n.T(key, AppLanguage.English));
            Assert.DoesNotContain("키체인", L10n.T(key, AppLanguage.Korean));
        });

    /// <summary>Swift escapes and printf placeholders as they are written in strings.json.</summary>
    private static string Text(string swift)
    {
        var index = 0;
        return Placeholder().Replace(
            swift.Replace("\\n", "\n").Replace("\\\"", "\""),
            _ => $"{{{index++}}}");
    }

    private static string MacTablePath()
    {
        const string table = "Sources/ClaudeUsage/Services/Localization.swift";
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var path = Path.Combine(folder.FullName, table);
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new FileNotFoundException("The macOS text table is not in this checkout.", table);
    }

    [GeneratedRegex(
        """
        "(?<key>gemini_\w+)": \[\.ko: "(?<ko>(?:[^"\\]|\\.)*)", \.en: "(?<en>(?:[^"\\]|\\.)*)"\]
        """)]
    private static partial Regex MacRow();

    [GeneratedRegex("%[@d]")]
    private static partial Regex Placeholder();
}
