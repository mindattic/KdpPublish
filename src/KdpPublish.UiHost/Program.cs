using KdpPublish.Contract;
using KdpPublish.Core;
using KdpPublish.UiHost;
using MindAttic.Components.Electron.Host;
using Prose.Core.Extensions;
using Prose.Core.Kdp;

// KdpPublish.Electron.exe --tour sets MINDATTIC_TOUR=1; the UiHost's own arguments are the desk's (LaunchMode). They only
// say what the mode is: LaunchRunner starts it, once Main asks, so a UiHost that was restarted never runs it again.
var mode = Environment.GetEnvironmentVariable("MINDATTIC_TOUR") == "1" ? new LaunchMode { Tour = true } : LaunchMode.Parse(args);

// Without args: ASP.NET would read them as settings.
var builder = WebApplication.CreateBuilder();
builder.AddElectronHost(host =>
{
    host.SingleInstance = true;
    // A tour opens no database, the log's SQLite file included; it logs to the console only.
    host.UseMindAtticLog = !mode.Tour;
});
builder.Services
    // Not AddProseServices: this host starts, so Prose's background services (home stats, search warmup) would run and
    // query the Prose database, even in a tour. The WPF app never starts its host, so they never ran there.
    .AddProseCoreServices()
    .AddSingleton(mode)
    // The KDP store is migrated (and its first-run import run) when the desk first waits for it; a tour never opens it.
    .AddSingleton(sp => new PublishingDesk(sp, () => sp.GetRequiredService<KdpStore>().EnsureReadyAsync()))
    .AddSingleton<DeskThread>()
    .AddSingleton(sp => new KdpSessionRecording(sp.GetRequiredService<ILogger<KdpSessionRecording>>()))
    .AddSingleton<KdpPane>()
    .AddSingleton<DeskStatePublisher>()
    .AddSingleton(sp => new LaunchRunner(
        args, mode, sp.GetRequiredService<PublishingDesk>(), sp.GetRequiredService<DeskThread>(), sp.GetRequiredService<DeskStatePublisher>(),
        browser => new DeskDiagnostics(sp, () => sp.GetRequiredService<KdpStore>().EnsureReadyAsync(), browser)))
    .AddHostedService(sp => sp.GetRequiredService<DeskStatePublisher>());
builder.AddContract<IKdpPublishMethods, AppMethods>();

var app = builder.Build();
app.MapElectronHost();
app.Run();
