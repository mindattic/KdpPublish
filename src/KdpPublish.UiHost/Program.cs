using KdpPublish.Contract;
using KdpPublish.UiHost;
using MindAttic.Components.Electron.Host;

var builder = WebApplication.CreateBuilder(args);
builder.AddElectronHost(host => host.SingleInstance = true);
builder.AddContract<IKdpPublishMethods, AppMethods>();

var app = builder.Build();
app.MapElectronHost();
app.Services.GetRequiredService<IElectronState>().Set(
    KdpPublishStatePaths.AppStatus,
    new AppStatusState(DateTimeOffset.UtcNow.ToString("O"), 0));
app.Run();
