using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Every picker of the settings window always has one choice, like the macOS buttons.</summary>
public sealed class SettingsPickerSelectionTests
{
    private const int KeyStates = 256;
    private const int ControlKey = 0x11;
    private const int LeftControlKey = 0xA2;
    private const byte Pressed = 0x80;

    public static TheoryData<string> Pickers =>
    [
        "ThemeList", "AppearanceList", "WidgetLayoutPicker", "CompanionSelectorGrid",
        "LanguageList", "SensitivityPicker", "AnimationPicker",
    ];

    [Theory]
    [MemberData(nameof(Pickers))]
    public void AClearedChoiceComesBack(string name) => Run(host =>
    {
        var picker = host.Find<ListBox>(name);
        var before = picker.SelectedValue;
        var chosen = SelectedItem(picker);

        chosen.SetCurrentValue(ListBoxItem.IsSelectedProperty, false);
        host.Settle();

        AssertChoice(picker, before);
        Assert.Same(chosen, SelectedItem(picker));
    });

    [Theory]
    [MemberData(nameof(Pickers))]
    public void ControlClickOnTheChosenItemChangesNothing(string name) => Run(host =>
    {
        var picker = host.Find<ListBox>(name);
        var before = picker.SelectedValue;

        WithControlKey(() => SelectedItem(picker).RaiseEvent(
            new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
            {
                RoutedEvent = UIElement.MouseLeftButtonDownEvent,
            }));
        host.Settle();

        AssertChoice(picker, before);
    });

    [Fact]
    public void AnotherChoiceStillWorksAfterwards() => Run(host =>
    {
        var picker = host.Find<ListBox>("ThemeList");
        SelectedItem(picker).SetCurrentValue(ListBoxItem.IsSelectedProperty, false);
        host.Settle();

        picker.SelectedIndex = 2;
        host.Settle();
        Assert.Equal(ThemeKind.Hybrid, host.Settings.Theme);

        host.Settings.Theme = ThemeKind.Aura;
        host.Settle();
        AssertChoice(picker, ThemeKind.Aura);
    });

    private static void Run(Action<SettingsWindowHost> body) => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture();
        using var host = new SettingsWindowHost(fixture);
        body(host);
    });

    private static ListBoxItem SelectedItem(ListBox picker) =>
        Assert.IsType<ListBoxItem>(picker.ItemContainerGenerator.ContainerFromItem(picker.SelectedItem));

    private static void AssertChoice(ListBox picker, object expected)
    {
        Assert.Equal(expected, picker.SelectedValue);
        Assert.False(Validation.GetHasError(picker), "The picker shows an error frame.");
        Assert.True(SelectedItem(picker).IsSelected);
    }

    /// <summary>Holds the control key down for this thread only. No other program sees it.</summary>
    private static void WithControlKey(Action action)
    {
        var before = new byte[KeyStates];
        Assert.True(GetKeyboardState(before));
        byte[] held = [.. before];
        held[ControlKey] = Pressed;
        held[LeftControlKey] = Pressed;
        Assert.True(SetKeyboardState(held));
        try
        {
            Assert.Equal(ModifierKeys.Control, Keyboard.Modifiers & ModifierKeys.Control);
            action();
        }
        finally
        {
            SetKeyboardState(before);
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetKeyboardState([Out] byte[] state);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetKeyboardState(byte[] state);
}
