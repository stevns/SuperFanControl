using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Transport.NamedPipes;
using Microsoft.AspNetCore.Hosting;
using SuperFanControl.Service;

// 1. Create the 'Conductor' of the application
// WebApplication is the modern way in.NET 10 to host services that need to talk to other apps.
var builder = WebApplication.CreateBuilder(args);

// 2. Prepare for gRPC communication
// This registers the gRPC engine so the service can understand the 'language' your TrayApp speaks.
builder.Services.AddGrpc();

// 3. Register the Singleton Worker
// This is vital: it ensures that the talking-part (gRPC) and the logic-part (BackgroundService)
// are looking at the exact same 'Brain' instance. 
builder.Services.AddSingleton<Worker>();

// 4. Register the Background Logic
// This tells Windows to run the 'ExecuteAsync' loop in your Worker.cs so the fans are constantly monitored.
builder.Services.AddHostedService(sp => sp.GetRequiredService<Worker>());

// 5. Setup the Secure Local Tunnel (Named Pipe)
// We tell Kestrel (the internal server) NOT to use a network port. 
// Instead, it opens a 'Named Pipe' which is local-only and invisible to your firewall.
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenNamedPipe("SuperFanControlPipe", listenOptions =>
    {
        // gRPC requires the HTTP/2 protocol to function over pipes.
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

// 6. Finalize the application build
var app = builder.Build();

// 7. Connect the Listener to the Brain
// This maps your gRPC logic (FanControlServiceImpl) to the pipe we just opened.
app.MapGrpcService<FanControlServiceImpl>();

// 8. Start the Conductor
app.Run();