using System.Windows;
using System.Windows.Controls;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Design;
using Image = System.Windows.Controls.Image;
using Orientation = System.Windows.Controls.Orientation;

namespace ClaudeUsage.Windows.Controls.Metrics;

/// <summary>The remark on a Daangn card. The emoji at its end is drawn in colour.</summary>
internal sealed class CommentLine : StackPanel
{
    private const double FontSize = 11;
    private const double EmojiSize = 16;
    private const double EmojiGap = 3;

    private readonly TextBlock _text;
    private readonly Image _emoji = new()
    {
        Width = EmojiSize,
        Height = EmojiSize,
        // The picture has clear edges, so it may overlap the lines above and below.
        Margin = new Thickness(EmojiGap, -1, 0, -1),
        VerticalAlignment = VerticalAlignment.Center,
        Visibility = Visibility.Collapsed,
    };

    private string? _comment;

    public CommentLine(DesignTokens tokens)
    {
        _text = UiText.Create(FontSize, FontWeights.Normal, tokens.TextTertiary);
        Orientation = Orientation.Horizontal;
        Children.Add(_text);
        Children.Add(_emoji);
    }

    public void Show(string comment)
    {
        if (_comment == comment)
        {
            return;
        }

        _comment = comment;
        var (text, emoji) = ColorEmoji.SplitTrailing(comment);
        var picture = emoji is null ? null : ColorEmoji.Picture(emoji);
        _text.Text = picture is null ? comment : text;
        _emoji.Source = picture;
        _emoji.Visibility = picture is null ? Visibility.Collapsed : Visibility.Visible;
        System.Windows.Automation.AutomationProperties.SetName(_text, comment);
    }
}
