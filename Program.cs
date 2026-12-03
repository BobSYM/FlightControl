using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Net.WebSockets;
using System.Resources;
using System.Text.Json;
using FlightControl;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseStaticFiles(new StaticFileOptions {
    FileProvider = new PhysicalFileProvider(Path.Combine(AppContext.BaseDirectory, "wwwroot", "vendor")),
    RequestPath = "/vendor"
});
var strings = new ResourceManager("FlightControl.Strings", typeof(Simulation).Assembly);
app.MapGet("/labels", () => strings.GetResourceSet(CultureInfo.InvariantCulture, true, true)!
    .Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!));
app.UseWebSockets();
app.MapGet("/sim", async (HttpContext http) =>
{
    if (!http.WebSockets.IsWebSocketRequest) { http.Response.StatusCode = 400; return; }
    using var ws = await http.WebSockets.AcceptWebSocketAsync();
    using var stop = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted);
    Controls input = new();
    long last = Stopwatch.GetTimestamp();
    async Task Receive()
    {
        var buffer = new byte[2048];
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        try {
            while (!stop.IsCancellationRequested) {
                int size = 0;
                WebSocketReceiveResult result;
                do {
                    result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer, size, buffer.Length-size), stop.Token);
                    if (result.MessageType == WebSocketMessageType.Close) return;
                    if (result.MessageType != WebSocketMessageType.Text || (!result.EndOfMessage && size+result.Count == buffer.Length))
                        throw new InvalidDataException("Invalid control frame.");
                    size += result.Count;
                } while (!result.EndOfMessage);
                var cmd = JsonSerializer.Deserialize<Controls>(buffer.AsSpan(0, size), options);
                if (cmd is null || !cmd.Valid) throw new InvalidDataException("Invalid control axes.");
                Volatile.Write(ref input, cmd);
                Interlocked.Exchange(ref last, Stopwatch.GetTimestamp());
            }
        } finally { stop.Cancel(); }
    }
    var receiver = Receive();
    try {
        var sim = new Simulation();
        int reset = 0;
        var clock = Stopwatch.StartNew();
        double previous = 0, remaining = 0;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1d/40));
        while (await timer.WaitForNextTickAsync(stop.Token)) {
            var cmd = Volatile.Read(ref input);
            if (Stopwatch.GetElapsedTime(Interlocked.Read(ref last)).TotalSeconds > .75)
                cmd = cmd with { Lift = 0, Yaw = 0, Roll = 0, Pitch = 0 };
            if (cmd.Reset != reset) { sim = new(); reset = cmd.Reset; }
            double now = clock.Elapsed.TotalSeconds;
            remaining += Math.Min(.1, now-previous);
            previous = now;
            while (remaining >= Simulation.Dt) { sim.Step(cmd); remaining -= Simulation.Dt; }
            await ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(sim.Snapshot()), WebSocketMessageType.Text, true, stop.Token);
        }
    } catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    finally {
        stop.Cancel();
        try { await receiver; } catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        if (ws.State == WebSocketState.CloseReceived)
            await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
    }
});
app.Run();
