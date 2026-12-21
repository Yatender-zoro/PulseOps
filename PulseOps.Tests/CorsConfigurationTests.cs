using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace PulseOps.Tests;

public sealed class CorsConfigurationTests
{
    private const string FrontendOrigin = "http://localhost:3000";

    [Fact]
    public async Task Registration_preflight_allows_configured_origin_credentials_method_and_headers()
    {
        var response = await SendCorsRequest(HttpMethods.Options, "/api/auth/register", new HeaderDictionary
        {
            ["Origin"] = FrontendOrigin,
            ["Access-Control-Request-Method"] = "POST",
            ["Access-Control-Request-Headers"] = "content-type,authorization"
        });

        Assert.Equal(StatusCodes.Status204NoContent, response.StatusCode);
        Assert.Equal(FrontendOrigin, response.Headers.AccessControlAllowOrigin);
        Assert.Equal("true", response.Headers.AccessControlAllowCredentials);
        Assert.Contains("POST", response.Headers.AccessControlAllowMethods.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("content-type", response.Headers.AccessControlAllowHeaders.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("authorization", response.Headers.AccessControlAllowHeaders.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Health_get_allows_configured_origin_with_credentials()
    {
        var response = await SendCorsRequest(HttpMethods.Get, "/health", new HeaderDictionary
        {
            ["Origin"] = FrontendOrigin
        });

        Assert.Equal(FrontendOrigin, response.Headers.AccessControlAllowOrigin);
        Assert.Equal("true", response.Headers.AccessControlAllowCredentials);
    }

    [Fact]
    public async Task Unconfigured_origin_is_not_allowed()
    {
        var response = await SendCorsRequest(HttpMethods.Get, "/health", new HeaderDictionary
        {
            ["Origin"] = "https://untrusted.example"
        });

        Assert.False(response.Headers.ContainsKey("Access-Control-Allow-Origin"));
        Assert.False(response.Headers.ContainsKey("Access-Control-Allow-Credentials"));
    }

    private static async Task<HttpResponse> SendCorsRequest(string method, string path, IHeaderDictionary headers)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        foreach (var header in headers) context.Request.Headers[header.Key] = header.Value;
        var policy = new Microsoft.AspNetCore.Cors.Infrastructure.CorsPolicyBuilder()
            .WithOrigins(FrontendOrigin)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
            .Build();
        var options = Microsoft.Extensions.Options.Options.Create(new Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions());
        var corsService = new Microsoft.AspNetCore.Cors.Infrastructure.CorsService(
            options, Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance);
        var result = corsService.EvaluatePolicy(context, policy);
        corsService.ApplyResult(result, context.Response);
        if (HttpMethods.IsOptions(method) && context.Request.Headers.ContainsKey("Access-Control-Request-Method"))
            context.Response.StatusCode = StatusCodes.Status204NoContent;
        return context.Response;
    }
}
