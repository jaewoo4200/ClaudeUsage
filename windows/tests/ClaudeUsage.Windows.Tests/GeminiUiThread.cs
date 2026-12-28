using System.Runtime.ExceptionServices;
using System.Windows.Threading;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// Runs a test on a thread with a WPF dispatcher, where every await returns to the same thread
/// as it does in the app.
/// </summary>
internal static class GeminiUiThread
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    public static void Run(Func<Task> test)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    await test();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                finally
                {
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            });
            Dispatcher.Run();
        })
        {
            IsBackground = true,
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(Limit), "The test did not finish in time.");
        if (failure is not null)
        {
            ExceptionDispatchInfo.Throw(failure);
        }
    }
}
