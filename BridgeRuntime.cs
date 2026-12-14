using System.Net;
using Microsoft.AspNetCore.Builder;

namespace ITWorkload.MediaAgent;

public sealed class BridgeRuntime : IAsyncDisposable
{
    private WebApplication? app;
    private readonly WindowsMedia media = new();
    private readonly SemaphoreSlim gate = new(1, 1);
    public bool Running => app is not null;

    public async Task Start(string origin, string token)
    {
        if (Running) return;
        var builder = WebApplication.CreateSlimBuilder(Array.Empty<string>());
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, AgentSecurity.Port);
            options.Limits.MaxRequestBodySize = 2048;
            options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(5);
            options.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(10);
        });
        var next = builder.Build();
        next.Use((context, continuation) => AgentSecurity.Handle(context, continuation, origin, token));
        next.MapGet("/v1/media", async (HttpContext context) =>
        {
            if (!await gate.WaitAsync(100, context.RequestAborted)) return Results.StatusCode(429);
            try { return Results.Json(new { session = await media.Read() }); }
            catch { return Results.Json(new { error = "Windows media session unavailable" }, statusCode: 503); }
            finally { gate.Release(); }
        });
        next.MapPost("/v1/command", async (HttpContext context) =>
        {
            if (!context.Request.HasJsonContentType()) return Results.StatusCode(415);
            MediaCommand? command;
            try { command = await context.Request.ReadFromJsonAsync<MediaCommand>(context.RequestAborted); }
            catch (System.Text.Json.JsonException) { return Results.BadRequest(); }
            if (command is null || !CommandPolicy.Valid(command)) return Results.BadRequest();
            if (!await gate.WaitAsync(100, context.RequestAborted)) return Results.StatusCode(429);
            try { return await media.Command(command) ? Results.Json(new { ok = true }) : Results.Conflict(new { error = "Session changed or command unavailable" }); }
            catch { return Results.Json(new { error = "Windows did not confirm the command" }, statusCode: 503); }
            finally { gate.Release(); }
        });
        try { await next.StartAsync(); app = next; }
        catch { await next.DisposeAsync(); throw; }
    }

    public async Task<MediaSnapshot?> Read()
    {
        if (!await gate.WaitAsync(100)) throw new InvalidOperationException("Состояние обновляется…");
        try { return await media.Read(); }
        finally { gate.Release(); }
    }

    public async Task Stop()
    {
        var previous = app;
        app = null;
        if (previous is null) return;
        try { using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4)); await previous.StopAsync(timeout.Token); }
        finally { await previous.DisposeAsync(); }
    }
    public async ValueTask DisposeAsync() => await Stop();
}

