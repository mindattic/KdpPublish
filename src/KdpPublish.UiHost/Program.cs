using KdpPublish.Contract;
using KdpPublish.Core;
using KdpPublish.UiHost;
using MindAttic.Components.Electron.Host;
using Prose.Core.Extensions;
using Prose.Core.Kdp;

// KdpPublish.Electron.exe --tour sets MINDATTIC_TOUR=1; the UiHost's own arguments are the desk's (LaunchMode).
var mode = Environment.GetEnvironmentVariable("MINDATTIC_TOUR") == "1" ? new LaunchMode { Tour = true } : LaunchMode.Parse(args);

var builder = WebApplication.CreateBuilder(args);
builder.AddElectronHost(host => host.SingleInstance = true);
builder.Services
    .AddProseServices()
    .AddSingleton(mode)
    // The KDP store is migrated (and its first-run import run) when the desk first waits for it; a tour never opens it.
    .AddSingleton(sp => new PublishingDesk(sp, () => sp.GetRequiredService<KdpStore>().EnsureReadyAsync()))
    .AddSingleton<DeskThread>()
    .AddSingleton(sp => new KdpSessionRecording(sp.GetRequiredService<ILogger<KdpSessionRecording>>()))
    .AddSingleton<KdpPane>()
    .AddSingleton<DeskStatePublisher>()
    .AddHostedService(sp => sp.GetRequiredService<DeskStatePublisher>());
builder.AddContract<IKdpPublishMethods, AppMethods>();

var app = builder.Build();
app.MapElectronHost();
app.Run();
