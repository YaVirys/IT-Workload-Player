using System.Net;

namespace ITWorkload.MediaAgent;

// In-process checks: no HTTP listener, no access to the user's real media session.
public static class ProtocolChecks
{
    public static async Task Run()
    {
        const string origin = "https://workload.example";
        var token = new string('A', 64);
        var checks = 0;
        void Check(bool success, string name) { if (!success) throw new Exception(name); checks++; }
        Check(AgentSecurity.ValidOrigin(origin), "HTTPS origin");
        Check(AgentSecurity.ValidOrigin("http://localhost:8090"), "localhost development");
        foreach (var invalid in new[] { "null", "*", "https://workload.example/", "https://workload.example/path", "http://192.168.0.23:8090", "https://user@workload.example" })
            Check(!AgentSecurity.ValidOrigin(invalid), "Reject origin: " + invalid);

        async Task<DefaultHttpContext> Request(string method = "GET", string? requestOrigin = origin,
            string? auth = null, string host = "127.0.0.1:17843", string remote = "127.0.0.1",
            string path = "/v1/media", string requestedMethod = "GET", string headers = "authorization")
        {
            var context = new DefaultHttpContext();
            context.Connection.RemoteIpAddress = IPAddress.Parse(remote);
            context.Request.Host = new HostString(host);
            context.Request.Method = method;
            context.Request.Path = path;
            if (requestOrigin is not null) context.Request.Headers.Origin = requestOrigin;
            if (auth is not null) context.Request.Headers.Authorization = auth;
            context.Request.Headers.AccessControlRequestMethod = requestedMethod;
            context.Request.Headers.AccessControlRequestHeaders = headers;
            context.Request.Headers["Access-Control-Request-Private-Network"] = "true";
            await AgentSecurity.Handle(context, _ => { context.Items["passed"] = true; return Task.CompletedTask; }, origin, token);
            return context;
        }
        var ok = await Request(auth: "Bearer " + token);
        Check(ok.Items.ContainsKey("passed") && ok.Response.Headers.AccessControlAllowOrigin == origin, "Authorized read");
        Check((await Request()).Response.StatusCode == 401, "Token required for metadata");
        Check((await Request(auth: "Bearer wrong")).Response.StatusCode == 401, "Invalid token");
        Check((await Request(requestOrigin: null)).Response.StatusCode == 403, "Missing origin");
        Check((await Request(requestOrigin: "https://evil.example", auth: "Bearer " + token)).Response.StatusCode == 403, "Foreign origin");
        Check((await Request(host: "evil.example:17843")).Response.StatusCode == 403, "DNS rebinding");
        Check((await Request(remote: "192.168.0.10")).Response.StatusCode == 403, "Non-loopback remote");
        var preflight = await Request(method: "OPTIONS");
        Check(preflight.Response.StatusCode == 204 && preflight.Response.Headers["Access-Control-Allow-Private-Network"] == "true", "Read/PNA preflight");
        Check((await Request(method: "OPTIONS", path: "/v1/command", requestedMethod: "POST", headers: "content-type, authorization")).Response.StatusCode == 204, "Command preflight");
        Check((await Request(method: "OPTIONS", headers: "x-untrusted")).Response.StatusCode == 403, "Unexpected header");
        Check((await Request(method: "OPTIONS", requestedMethod: "DELETE")).Response.StatusCode == 403, "Unexpected method");
        Check((await Request(method: "POST", path: "/v1/command")).Response.StatusCode == 401, "Commands require token");

        var id = Guid.NewGuid().ToString();
        var snapshot = new MediaSnapshot(id, "test-fixture", "Fixture", "", null, false, 0, 10, 1, new(true, true, true));
        foreach (var action in new[] { "previous", "toggle", "next" })
        {
            var command = new MediaCommand(action, id);
            Check(CommandPolicy.Valid(command) && CommandPolicy.Allowed(command, snapshot), action);
            Check(!CommandPolicy.Allowed(command, null), action + " without session");
        }
        Check(!CommandPolicy.Allowed(new("next", Guid.NewGuid().ToString()), snapshot), "Stale session");
        Check(!CommandPolicy.Valid(new("seek", id)), "Command allowlist");
        Check(!CommandPolicy.Valid(new("next", "")), "Session id required");
        Check(!CommandPolicy.Allowed(new("toggle", id), snapshot with { Controls = new(true, false, true) }), "Unsupported command");
        Console.WriteLine("PASS: " + checks + " in-process protocol and command-policy checks. No real playback commands sent.");
    }
}

