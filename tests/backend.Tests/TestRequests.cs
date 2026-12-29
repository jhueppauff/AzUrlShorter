using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Shorter.Backend.Tests;

internal static class TestRequests
{
    public static HttpRequest Create(string? userName = "alice", string? body = null, string[]? roles = null)
    {
        var request = new DefaultHttpContext().Request;

        if (userName != null)
        {
            var principal = JsonSerializer.Serialize(new
            {
                identityProvider = "aad",
                userId = "id-1",
                userDetails = userName,
                userRoles = roles ?? ["anonymous", "authenticated"],
            });
            request.Headers["x-ms-client-principal"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(principal));
        }

        request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body ?? string.Empty));
        return request;
    }
}
