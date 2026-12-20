using KdpPublish.Contract;
using KdpPublish.UiHost;
using MindAttic.Components.Electron.Host;

var builder = WebApplication.CreateBuilder(args);
builder.AddElectronHost(host => host.SingleInstance = true);
builder.AddContract<IKdpPublishMethods, AppMethods>();

var app = builder.Build();
app.MapElectronHost();
app.Run();
