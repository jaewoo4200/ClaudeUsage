using System.Runtime.CompilerServices;
using ClaudeUsage.Windows.Controls.Companions;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// The result of a test must not depend on a locked PC, a display that is off or a disconnected
/// remote session, so by default the tests do not ask the real screen. A test that needs one of
/// these states makes its own <see cref="ScreenState"/>.
/// </summary>
internal static class TestScreen
{
    [ModuleInitializer]
    internal static void Replace() => ScreenState.Current = new ScreenState(_ => false);
}
