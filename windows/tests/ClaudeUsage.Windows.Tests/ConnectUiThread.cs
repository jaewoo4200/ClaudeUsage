using System.Runtime.ExceptionServices;
using System.Windows.Threading;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Runs one test body on a fresh STA thread with a running dispatcher.</summary>
internal static class ConnectUiThread
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    internal static void Run(Action action) => Run(() =>
    {
        action();
        return Task.CompletedTask;
    });

    internal static void Run(Func<Task> action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    await action();
                }
                catch (Exception exception)
                {
                    failure = ExceptionDispatchInfo.Capture(exception);
                }
                finally
                {
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            });
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        Assert.True(thread.Join(Limit), "The UI test did not finish in time.");
        failure?.Throw();
    }

    /// <summary>Lets layout, bindings and input that are already queued finish.</summary>
    internal static Task SettleAsync() =>
        Dispatcher.CurrentDispatcher.InvokeAsync(static () => { }, DispatcherPriority.ApplicationIdle).Task;

    internal static async Task WaitUntilAsync(Func<bool> condition, string expectation)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail($"Timed out: {expectation}");
    }
}
