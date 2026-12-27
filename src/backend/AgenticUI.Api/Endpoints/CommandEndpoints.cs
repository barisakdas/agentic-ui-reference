using System.Security.Cryptography;
using AgenticUI.Application.Approvals;

namespace AgenticUI.Api.Endpoints;

/// <summary>Where the user's decision arrives. The assistant has no tool that calls these endpoints.</summary>
public static class CommandEndpoints
{
    public static void MapCommandEndpoints(this IEndpointRouteBuilder app)
    {
        var commands = app.MapGroup("/api/agent/commands/{id}").WithTags("Approvals");

        commands.MapPost("/confirm", (string id, HttpContext http, CommandApprovals approvals, CancellationToken ct) =>
            approvals.ConfirmAsync(id, AgentSession.GetOrCreate(http), ct));

        commands.MapPost("/reject", (string id, HttpContext http, CommandApprovals approvals) =>
            approvals.Reject(id, AgentSession.GetOrCreate(http)));
    }
}

/// <summary>
/// Ties a pending command to the browser it was created for. This is not a login: the demo has no users.
/// In a real application, use the id of the signed-in user together with their session.
/// </summary>
internal static class AgentSession
{
    private const string CookieName = "agentic-ui-session";

    public static string GetOrCreate(HttpContext http)
    {
        if (http.Request.Cookies.TryGetValue(CookieName, out var existing) && !string.IsNullOrEmpty(existing))
            return existing;

        var id = RandomNumberGenerator.GetHexString(32);
        http.Response.Cookies.Append(CookieName, id, new CookieOptions
        {
            HttpOnly = true,
            // Other sites cannot send this cookie, so they cannot confirm a command on the user's behalf.
            SameSite = SameSiteMode.Strict,
            Secure = http.Request.IsHttps
        });
        return id;
    }
}
