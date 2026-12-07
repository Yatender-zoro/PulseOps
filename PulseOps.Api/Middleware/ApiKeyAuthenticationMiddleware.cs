
using System.Security.Claims;
using PulseOps.Application.Interfaces;
using PulseOps.Application.Security;

namespace PulseOps.Api.Middleware;

public class ApiKeyAuthenticationMiddleware
{
    private readonly RequestDelegate _next;

    public ApiKeyAuthenticationMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext context,
        IProjectRepository projectRepository)
    {
        // Only protect event ingestion for now
        if (context.Request.Path.Equals("/api/events",
            StringComparison.OrdinalIgnoreCase)
            && HttpMethods.IsPost(context.Request.Method))
        {
            if (!context.Request.Headers.TryGetValue(
                "X-API-Key", out var apiKey))
            {
                context.Response.StatusCode = 401;
                await context.Response.WriteAsync("API key is missing.");
                return;
            }

            var apiKeyHash = ApiKeyGenerator.Hash(apiKey.ToString());

            var project = await projectRepository
                .GetByApiKeyHashAsync(apiKeyHash);

            if (project is null)
            {
                context.Response.StatusCode = 401;
                await context.Response.WriteAsync("Invalid API key.");
                return;
            }

            context.Items["ProjectId"] = project.Id;
        }

        await _next(context);
    }
}
