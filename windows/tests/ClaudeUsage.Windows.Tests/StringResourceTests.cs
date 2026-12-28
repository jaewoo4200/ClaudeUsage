using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ClaudeUsage.Windows.Tests;

/// <summary>The texts that only Windows needs. All others are shared with macOS in strings.json.</summary>
public sealed partial class StringResourceTests
{
    private static readonly XName KeyAttribute = XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml");
    private static readonly string Source = FindSource();
    private static readonly string[] Korean = KeysOf("ko");

    [Fact]
    public void BothLanguagesHaveTheSameTexts() => Assert.Equal(Korean.Order(), KeysOf("en").Order());

    [Fact]
    public void EveryTextIsUsedAndEveryUsedTextExists() =>
        Assert.Equal(Korean.Order(), UsedKeys().Distinct().Order());

    /// <summary>The shared texts call it a pet, and a service is switched off, not an integration.</summary>
    [Theory]
    [InlineData("ko", "컴패니언")]
    [InlineData("ko", "연동")]
    [InlineData("en", "integration")]
    public void TheTextsUseTheWordsOfTheSharedOnes(string language, string otherWord) =>
        Assert.DoesNotContain(Texts(language), text => text.Value.Contains(otherWord, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<string> UsedKeys() => Directory
        .EnumerateFiles(Source, "*.*", SearchOption.AllDirectories)
        .Where(path => Path.GetExtension(path) is ".cs" or ".xaml")
        .Where(path => !IsBuildOutput(path) && !Path.GetFileName(path).StartsWith("Strings.", StringComparison.Ordinal))
        .SelectMany(path => TextKey().Matches(File.ReadAllText(path)).Select(match => match.Groups["key"].Value));

    private static bool IsBuildOutput(string path) =>
        Path.GetRelativePath(Source, path).Split(Path.DirectorySeparatorChar)[0] is "bin" or "obj";

    private static string[] KeysOf(string language) =>
        [.. Texts(language).Select(text => (string)text.Attribute(KeyAttribute)!)];

    private static IEnumerable<XElement> Texts(string language) =>
        XDocument.Load(Path.Combine(Source, "Resources", $"Strings.{language}.xaml")).Root!.Elements();

    private static string FindSource()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var source = Path.Combine(folder.FullName, "src", "ClaudeUsage.Windows");
            if (Directory.Exists(source))
            {
                return source;
            }
        }

        throw new DirectoryNotFoundException("The source of the app was not found.");
    }

    /// <summary>A key in quotes in C#, or after DynamicResource in XAML.</summary>
    [GeneratedRegex("""(?:"|Resource )(?<key>(?:App|Flyout|Settings|UI)\.[A-Za-z]+)(?:"|})""")]
    private static partial Regex TextKey();
}
