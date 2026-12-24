using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Shows controls in a real window far off screen, without taking the focus.</summary>
internal sealed class WpfTestHost : IDisposable
{
    /// <summary>Far more than a slow PC needs, so that only a test that never ends reaches it.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    private readonly Window _window;

    public WpfTestHost(AppSettings settings, UIElement content, bool highContrast = false)
    {
        _window = new Window
        {
            Content = content,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            SizeToContent = SizeToContent.WidthAndHeight,
            ShowInTaskbar = false,
            ShowActivated = false,
            Left = -20_000,
            Top = -20_000,
        };
        ApplyTheme(settings, highContrast);
    }

    public Window Window => _window;

    /// <summary>
    /// Runs a test body on a new STA thread and reports its failure here. The dispatcher is shut down
    /// afterwards: parts of .NET that heard of this thread first, such as the list of screens, call it
    /// for as long as the process lives and would wait for a dispatcher that nobody runs any more.
    /// </summary>
    public static void Run(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        })
        {
            IsBackground = true,
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(Limit), "The WPF test did not finish in time.");
        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
        }
    }

    public void ApplyTheme(AppSettings settings, bool highContrast = false)
    {
        ThemeResourceManager.ApplyResources(_window.Resources, settings, highContrast);
        Settle();
    }

    public void Show()
    {
        _window.Show();
        Settle();
    }

    public void Hide()
    {
        _window.Hide();
        Settle();
    }

    /// <summary>Finishes layout and everything queued on the dispatcher.</summary>
    public void Settle()
    {
        _window.UpdateLayout();
        _window.Dispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);
    }

    public void Dispose() => _window.Close();

    public static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match)
            {
                yield return match;
            }

            foreach (var nested in Descendants<T>(child))
            {
                yield return nested;
            }
        }
    }

    /// <summary>The colours of a control at 100% scaling, row by row.</summary>
    public static Color[] Pixels(FrameworkElement element, out int width)
    {
        width = (int)Math.Ceiling(element.ActualWidth);
        var height = (int)Math.Ceiling(element.ActualHeight);
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(element);
        var bytes = new byte[width * height * 4];
        bitmap.CopyPixels(bytes, width * 4, 0);
        return [.. bytes.Chunk(4).Select(pixel => Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]))];
    }
}
