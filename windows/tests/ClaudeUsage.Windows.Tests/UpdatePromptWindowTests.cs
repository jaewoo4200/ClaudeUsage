using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ClaudeUsage.Core.Updates;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Views;

namespace ClaudeUsage.Windows.Tests;

public sealed class UpdatePromptWindowTests
{
    private const double OuterMargin = 20;

    private static readonly AvailableUpdate Update = new(
        new ReleaseVersion(1, 9, 0),
        "windows-v1.9.0",
        new Uri("https://github.com/jaewoo4200/ClaudeUsage/releases/tag/windows-v1.9.0"));

    [Theory]
    [InlineData(AppLanguage.Korean, AppearanceMode.Light, "v1.9.0 업데이트 가능", "현재 버전 1.8.2 → 새 버전 v1.9.0")]
    [InlineData(AppLanguage.English, AppearanceMode.Dark, "v1.9.0 is available", "Installed: 1.8.2 → New: v1.9.0")]
    public void TheQuestionNamesBothVersionsAndFitsItsWindow(
        AppLanguage language,
        AppearanceMode appearance,
        string heading,
        string detailStart) =>
        WpfTestHost.Run(() =>
        {
            var settings = new AppSettings { Language = language, Appearance = appearance };
            var window = new UpdatePromptWindow(settings, "1.8.2", Update);
            window.Resources.MergedDictionaries.Add((ResourceDictionary)Application.LoadComponent(
                new Uri("/ClaudeUsage.Windows;component/Resources/Colors.xaml", UriKind.Relative)));
            ThemeResourceManager.ApplyResources(window.Resources, settings, highContrast: false);

            var content = Layout(window);

            var headingText = Find<TextBlock>(window, "HeadingText");
            var detailText = Find<TextBlock>(window, "DetailText");
            Assert.Equal(heading, headingText.PlainText());
            Assert.StartsWith(detailStart + "\n", detailText.PlainText(), StringComparison.Ordinal);
            Assert.Equal(13, headingText.FontSize);
            Assert.Equal(11, detailText.FontSize);
            Assert.True(content.DesiredSize.Height is > 100 and < 200, $"{content.DesiredSize}");
            foreach (var name in new[] { "LaterButton", "OpenReleaseButton" })
            {
                var button = Find<Button>(window, name);
                var left = button.TranslatePoint(default, content).X;
                Assert.True(left >= 0 && left + button.ActualWidth <= content.ActualWidth, name);
            }

            Assert.Equal(
                window.FindResource("AccentForegroundBrush"),
                Find<Button>(window, "OpenReleaseButton").Foreground);
            Assert.True(Find<Image>(window, "AppIcon").Source.Width > 0);
            SaveRender(window, content, $"update-prompt-{language}-{appearance}.png");
            window.Close();
        });

    [Fact]
    public void EnterOpensTheReleaseAndEscapeIsLater() => WpfTestHost.Run(() =>
    {
        var window = new UpdatePromptWindow(new AppSettings(), "1.8.2", Update);

        Assert.True(Find<Button>(window, "OpenReleaseButton").IsDefault);
        Assert.True(Find<Button>(window, "LaterButton").IsCancel);
        window.Close();
    });

    [Theory]
    [InlineData("OpenReleaseButton", true)]
    [InlineData("LaterButton", false)]
    [InlineData(null, false)]
    public void TheAnswerIsTheButtonThatClosedTheWindow(string? buttonName, bool expected) => WpfTestHost.Run(() =>
    {
        var settings = new AppSettings { Language = AppLanguage.English };
        var prompt = new WindowUpdatePrompt(settings, () => null);

        var answer = prompt.AskAsync("1.8.2", Update);
        var window = OpenWindow(prompt);
        Assert.True(window.Topmost);
        Assert.False(answer.IsCompleted);
        prompt.Activate();
        if (buttonName is null)
        {
            window.Close();
        }
        else
        {
            Find<Button>(window, buttonName).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        }

        Assert.True(answer.Wait(TimeSpan.FromSeconds(5)));
        Assert.Equal(expected, answer.Result);
        prompt.Activate();
    });

    [Fact]
    public void TheQuestionBelongsToAnOpenSettingsWindow() => WpfTestHost.Run(() =>
    {
        var settingsWindow = new Window
        {
            Width = 120,
            Height = 80,
            ShowActivated = false,
            ShowInTaskbar = false,
            WindowStyle = WindowStyle.ToolWindow,
        };
        var prompt = new WindowUpdatePrompt(new AppSettings(), () => settingsWindow);
        var beforeShow = prompt.Create("1.8.2", Update);
        Assert.Null(beforeShow.Owner);
        Assert.True(beforeShow.Topmost);
        beforeShow.Close();

        settingsWindow.Show();
        var window = prompt.Create("1.8.2", Update);

        Assert.Same(settingsWindow, window.Owner);
        Assert.False(window.Topmost);
        Assert.Equal(WindowStartupLocation.CenterOwner, window.WindowStartupLocation);
        window.Close();
        settingsWindow.Close();
    });

    private static UpdatePromptWindow OpenWindow(WindowUpdatePrompt prompt) =>
        (UpdatePromptWindow)typeof(WindowUpdatePrompt)
            .GetField("_window", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(prompt)!;

    private static FrameworkElement Layout(Window window)
    {
        var content = (FrameworkElement)window.Content;
        content.Measure(new Size(window.Width, double.PositiveInfinity));
        content.Arrange(new Rect(content.DesiredSize));
        content.UpdateLayout();
        return content;
    }

    /// <summary>Set CLAUDEUSAGE_RENDER_DIR to look at the window.</summary>
    private static void SaveRender(Window window, FrameworkElement content, string fileName)
    {
        if (Environment.GetEnvironmentVariable("CLAUDEUSAGE_RENDER_DIR") is not { Length: > 0 } folder)
        {
            return;
        }

        const double scale = 2;
        var size = new Size(content.ActualWidth + (2 * OuterMargin), content.ActualHeight + (2 * OuterMargin));
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            context.DrawRectangle(window.Background, null, new Rect(size));
            context.DrawRectangle(
                new VisualBrush(content) { Stretch = Stretch.None },
                null,
                new Rect(OuterMargin, OuterMargin, content.ActualWidth, content.ActualHeight));
        }

        var bitmap = new RenderTargetBitmap(
            (int)(size.Width * scale),
            (int)(size.Height * scale),
            96 * scale,
            96 * scale,
            PixelFormats.Pbgra32);
        bitmap.Render(drawing);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, fileName));
        encoder.Save(file);
    }

    private static T Find<T>(Window window, string name)
        where T : FrameworkElement => Assert.IsType<T>(window.FindName(name));
}
