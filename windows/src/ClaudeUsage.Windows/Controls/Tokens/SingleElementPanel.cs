using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>
/// A stack of texts that a screen reader reads as one element. Set
/// <c>AutomationProperties.Name</c> to the whole sentence.
/// </summary>
public sealed class SingleElementPanel : StackPanel
{
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(SingleElementPanel owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string GetClassNameCore() => nameof(SingleElementPanel);

        protected override List<AutomationPeer>? GetChildrenCore() => null;

        protected override bool IsControlElementCore() => true;

        protected override bool IsContentElementCore() => true;
    }
}
