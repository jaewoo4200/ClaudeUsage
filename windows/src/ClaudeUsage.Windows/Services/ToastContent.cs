using System.Text;
using System.Xml.Linq;

namespace ClaudeUsage.Windows.Services;

/// <summary>Builds a silent two-line toast. Text is added as XML nodes, never as markup.</summary>
internal static class ToastContent
{
    public static string Build(string title, string body)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(body);
        var toast = new XElement(
            "toast",
            new XElement(
                "visual",
                new XElement(
                    "binding",
                    new XAttribute("template", "ToastGeneric"),
                    new XElement("text", Printable(title)),
                    new XElement("text", Printable(body)))),
            new XElement("audio", new XAttribute("silent", "true")));
        return toast.ToString(SaveOptions.DisableFormatting);
    }

    /// <summary>Limit names come from servers. XML 1.0 cannot hold most control characters.</summary>
    private static string Printable(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value == '\n' || (!Rune.IsControl(rune) && rune.Value is not (0xFFFE or 0xFFFF)))
            {
                result.Append(rune);
            }
        }

        return result.ToString();
    }
}
