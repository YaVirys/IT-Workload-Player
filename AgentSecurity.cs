using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Primitives;

namespace ITWorkload.MediaAgent;

public static class AgentSecurity
{
    public const int Port = 17843;
    public static bool ValidOrigin(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && origin == uri.GetLeftPart(UriPartial.Authority)
        && string.IsNullOrEmpty(uri.UserInfo)
        && (uri.Scheme == "https" || uri.Scheme == "http" && uri.IsLoopback);

    public static async Task Handle(HttpContext context, RequestDelegate next, string origin, string token)
    {
        var request = context.Request;
        var response = context.Response;
        response.Headers.CacheControl = "no-store";
        response.Headers["X-Content-Type-Options"] = "nosniff";
        response.Headers["Vary"] = "Origin";
        if (context.Connection.RemoteIpAddress is not { } address || !IPAddress.IsLoopback(address)
            || request.Host.Value != "127.0.0.1:" + Port
            || request.Headers.Origin.Count != 1 || request.Headers.Origin[0] != origin)
        {
            response.StatusCode = 403;
            return;
        }
        response.Headers.AccessControlAllowOrigin = origin;
        if (request.Method == "OPTIONS")
        {
            var method = request.Headers.AccessControlRequestMethod.ToString();
            var headers = request.Headers.AccessControlRequestHeaders.ToString().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (!(request.Path == "/v1/media" && method == "GET" || request.Path == "/v1/command" && method == "POST")
                || headers.Any(header => !header.Equals("authorization", StringComparison.OrdinalIgnoreCase) && !header.Equals("content-type", StringComparison.OrdinalIgnoreCase)))
            {
                response.StatusCode = 403;
                return;
            }
            response.Headers.AccessControlAllowMethods = "GET, POST";
            response.Headers.AccessControlAllowHeaders = "Authorization, Content-Type";
            // Compatibility with browsers implementing the older PNA preflight.
            if (request.Headers["Access-Control-Request-Private-Network"] == "true")
                response.Headers["Access-Control-Allow-Private-Network"] = "true";
            response.StatusCode = 204;
            return;
        }
        var expected = Encoding.ASCII.GetBytes("Bearer " + token);
        var supplied = Encoding.UTF8.GetBytes(request.Headers.Authorization.ToString());
        if (request.Headers.Authorization.Count != 1 || !CryptographicOperations.FixedTimeEquals(expected, supplied))
        {
            response.StatusCode = 401;
            return;
        }
        await next(context);
    }
}

public record MediaCommand(string Action, string SessionId);
public record MediaControls(bool Previous, bool Toggle, bool Next);
public record MediaSnapshot(string Id, string Source, string Title, string Artist, string? Artwork,
    bool Playing, double Position, double Duration, double Rate, MediaControls Controls);
public static class CommandPolicy
{
    public static bool Valid(MediaCommand command) => Guid.TryParse(command.SessionId, out _) && command.Action is "previous" or "toggle" or "next";
    public static bool Allowed(MediaCommand command, MediaSnapshot? snapshot) =>
        snapshot is not null && command.SessionId == snapshot.Id && command.Action switch
        {
            "previous" => snapshot.Controls.Previous,
            "toggle" => snapshot.Controls.Toggle,
            "next" => snapshot.Controls.Next,
            _ => false
        };
}

