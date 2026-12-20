using System.Windows;
using KdpPublish.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Prose.Core.Extensions;

namespace KdpPublish;

/// <summary>
/// Same DI shape as the CLI's <c>BuildCoreServices</c> (Host.CreateDefaultBuilder +
/// AddProseServices) — one registration point shared with every other
/// Prose.* front end.
/// </summary>
public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    /// <summary>Completes once the KDP store is migrated and its first-run import has run.</summary>
    public static Task StoreReady { get; private set; } = Task.CompletedTask;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

#if DEBUG
        // Log any unhandled exception anywhere in the app (WPF dispatcher + AppDomain-wide).
        var logPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kdppublish-error.log");
        DispatcherUnhandledException += (_, ex) =>
        {
            System.IO.File.AppendAllText(logPath, $"[{DateTime.Now:O}] DISPATCHER: {ex.Exception}\n\n");
            ex.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, ex) =>
            System.IO.File.AppendAllText(logPath, $"[{DateTime.Now:O}] APPDOMAIN: {ex.ExceptionObject}\n\n");
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, ex) =>
        {
            System.IO.File.AppendAllText(logPath, $"[{DateTime.Now:O}] TASK: {ex.Exception}\n\n");
            ex.SetObserved();
        };
#endif

        var host = Host.CreateDefaultBuilder()
            .ConfigureServices((_, services) => services.AddProseServices())
            .Build();

        Services = host.Services;

        // `--tour`: sample books only, never connects to KDP (MainWindow.Tour.cs). Every other mode
        // is described on LaunchMode.
        var mode = LaunchMode.Parse(e.Args);

        // The KDP store (machine-local SQLite): apply migrations and, on the very first run, the
        // one-time import of the legacy JSON files. Started here, awaited by MainWindow before it
        // builds the first manifest, so the window can open while it runs.
        if (!mode.Tour)
            StoreReady = Services.GetRequiredService<Prose.Core.Kdp.KdpStore>().EnsureReadyAsync();

        new MainWindow(mode).Show();
    }
}
