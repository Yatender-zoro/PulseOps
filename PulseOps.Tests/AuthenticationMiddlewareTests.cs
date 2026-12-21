using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Moq;
using PulseOps.Api.Middleware;
using PulseOps.Application.Interfaces;
using PulseOps.Application.Security;
using PulseOps.Domain.Entities;
using Xunit;

namespace PulseOps.Tests;

public sealed class AuthenticationMiddlewareTests
{
    [Fact]
    public async Task Ingestion_key_authentication_sets_project_id()
    {
        var project = Project.Create("Demo", "", ApiKeyGenerator.Hash("secret"));
        var repository = new Mock<IProjectRepository>();
        repository.Setup(x => x.GetByApiKeyHashAsync(ApiKeyGenerator.Hash("secret"))).ReturnsAsync(project);
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/events";
        context.Request.Headers["X-API-Key"] = "secret";
        var continued = false;

        await new ApiKeyAuthenticationMiddleware(_ => { continued = true; return Task.CompletedTask; })
            .InvokeAsync(context, repository.Object);

        Assert.True(continued);
        Assert.Equal(project.Id, context.Items["ProjectId"]);
    }

    [Theory]
    [InlineData(null, "", 401)]
    [InlineData("X-API-Key", "bad", 401)]
    public async Task Ingestion_key_authentication_rejects_missing_or_invalid_key(string? header, string value, int status)
    {
        var repository = new Mock<IProjectRepository>();
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/events";
        if (header is not null) context.Request.Headers[header] = value;

        await new ApiKeyAuthenticationMiddleware(_ => Task.CompletedTask).InvokeAsync(context, repository.Object);

        Assert.Equal(status, context.Response.StatusCode);
    }

    [Theory]
    [InlineData("admin-secret", 200)]
    [InlineData("incorrect-key", 401)]
    [InlineData(null, 401)]
    public async Task Admin_middleware_protects_platform_admin_routes(string? suppliedKey, int expectedStatus)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Admin:ApiKey"] = "admin-secret" }).Build();
        var middleware = new AdminApiKeyMiddleware(_ => Task.CompletedTask, configuration);
        var allowed = new DefaultHttpContext();
        allowed.Request.Path = "/api/admin/projects/unowned";
        if (suppliedKey is not null) allowed.Request.Headers["X-Admin-Key"] = suppliedKey;
        await middleware.InvokeAsync(allowed);
        Assert.Equal(expectedStatus, allowed.Response.StatusCode);
    }

    [Theory]
    [InlineData("/api/auth/login")]
    [InlineData("/api/projects")]
    [InlineData("/api/events")]
    public async Task Admin_middleware_does_not_intercept_non_admin_routes(string path)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Admin:ApiKey"] = "admin-secret" }).Build();
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        await new AdminApiKeyMiddleware(_ => Task.CompletedTask, configuration).InvokeAsync(context);
        Assert.Equal(200, context.Response.StatusCode);
    }
}
