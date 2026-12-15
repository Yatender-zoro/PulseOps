using System.Security.Cryptography;
using System.Text;

namespace PulseOps.Api.Middleware;

public sealed class AdminApiKeyMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IConfiguration _configuration;

    public AdminApiKeyMiddleware(RequestDelegate next, IConfiguration configuration)
    {
        _next = next;
        _configuration = configuration;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/api") ||
            (context.Request.Path.Equals("/api/events", StringComparison.OrdinalIgnoreCase) &&
             HttpMethods.IsPost(context.Request.Method)))
        {
            await _next(context);
            return;
        }

        var expected = _configuration["Admin:ApiKey"];
        if (string.IsNullOrWhiteSpace(expected))
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(new { message = "Management API is not configured." });
            return;
        }

        if (!context.Request.Headers.TryGetValue("X-Admin-Key", out var provided) ||
            !FixedTimeEquals(expected, provided.ToString()))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { message = "A valid X-Admin-Key is required." });
            return;
        }

        await _next(context);
    }

    private static bool FixedTimeEquals(string expected, string provided)
    {
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        return expectedBytes.Length == providedBytes.Length &&
               CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }
}
