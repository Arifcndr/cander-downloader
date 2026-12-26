using System.Windows;

namespace com.canderlabs.core;

public partial class App : Application
{
    private EventWaitHandle? _signal;
    private RegisteredWaitHandle? _wait;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        bool silent = e.Args.Any(a => a.TrimStart('-', '/').Equals("silent", StringComparison.OrdinalIgnoreCase));
        _signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CanderDownloader.UI.v2", out bool first);
        if (!first)
        {
            if (!silent) _signal.Set();
            Shutdown();
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        _wait = ThreadPool.RegisterWaitForSingleObject(_signal,
            (_, _) => Dispatcher.InvokeAsync(() => window.Reveal()), null, Timeout.Infinite, false);
        if (!silent) window.Reveal();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _wait?.Unregister(null);
        _signal?.Dispose();
        base.OnExit(e);
    }
}
