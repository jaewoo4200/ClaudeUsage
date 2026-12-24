using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>
/// A read-only text to select and copy from that wraps like <see cref="WholeWordText"/>. The
/// clipboard and screen readers get it without the word joiners.
/// </summary>
public sealed class WholeWordTextBox : System.Windows.Controls.TextBox
{
    public WholeWordTextBox()
    {
        IsReadOnly = true;
        TextWrapping = TextWrapping.Wrap;
        System.Windows.DataObject.AddCopyingHandler(this, OnCopying);
    }

    /// <summary>Use this instead of <see cref="System.Windows.Controls.TextBox.Text"/>.</summary>
    public void Show(string text) => Text = WholeWordText.Join(text);

    protected override AutomationPeer OnCreateAutomationPeer() => new PlainTextPeer(this);

    /// <summary>Also runs for a text that is dragged to another window.</summary>
    private static void OnCopying(object sender, DataObjectCopyingEventArgs e)
    {
        foreach (var format in new[] { System.Windows.DataFormats.UnicodeText, System.Windows.DataFormats.Text })
        {
            if (e.DataObject.GetData(format) is string text)
            {
                e.DataObject.SetData(format, WholeWordText.Plain(text));
            }
        }
    }

    private sealed class PlainTextPeer(WholeWordTextBox owner) : TextBoxAutomationPeer(owner), IValueProvider
    {
        bool IValueProvider.IsReadOnly => true;

        string IValueProvider.Value => WholeWordText.Plain(((WholeWordTextBox)Owner).Text);

        /// <summary>The text pattern is left out, because its ranges hold the joiners.</summary>
        public override object? GetPattern(PatternInterface patternInterface) =>
            patternInterface == PatternInterface.Text ? null : base.GetPattern(patternInterface);

        void IValueProvider.SetValue(string value) =>
            throw new InvalidOperationException("The text is read-only.");
    }
}
