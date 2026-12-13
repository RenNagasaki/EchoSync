using Echosync.Server.Hosting;

var app = EchosyncServerHost.Build(args);
await app.RunAsync();
