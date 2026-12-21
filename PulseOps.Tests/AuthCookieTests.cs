using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Moq;
using PulseOps.Api.Controllers;
using PulseOps.Application.Interfaces;
using PulseOps.Domain.Entities;
using Xunit;

namespace PulseOps.Tests;

public sealed class AuthCookieTests
{
    [Fact]
    public async Task Login_uses_secure_cross_site_cookie_for_https_frontend()
    {
        var response = await Login("https://pulseops-dashboard-yatender.vercel.app", "pulseops-799c.onrender.com", "https");
        var cookie = Assert.Single(response.Headers.SetCookie.ToArray());
        Assert.Contains("SameSite=None", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("HttpOnly", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_keeps_local_http_cookie_usable()
    {
        var response = await Login("http://localhost:3000", "localhost", "http");
        var cookie = Assert.Single(response.Headers.SetCookie.ToArray());
        Assert.Contains("SameSite=Strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("HttpOnly", cookie, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<HttpResponse> Login(string frontendOrigin, string apiHost, string scheme)
    {
        var user = User.Create("user@example.test", "password-hash");
        var users = new Mock<IUserRepository>();
        users.Setup(repository => repository.GetByEmailAsync(user.Email)).ReturnsAsync(user);
        users.Setup(repository => repository.AddRefreshTokenAsync(It.IsAny<RefreshToken>())).Returns(Task.CompletedTask);

        var hasher = new Mock<IPasswordHasher<User>>();
        hasher.Setup(service => service.VerifyHashedPassword(user, user.PasswordHash, "Correct-Horse-1!"))
            .Returns(PasswordVerificationResult.Success);

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Frontend:Origin"] = frontendOrigin,
            ["Jwt:SigningKey"] = "test-signing-key-with-more-than-32-bytes",
            ["Jwt:Issuer"] = "PulseOps",
            ["Jwt:Audience"] = "PulseOps.Web"
        }).Build();
        var controller = new AuthController(users.Object, configuration, hasher.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
        controller.HttpContext.Request.Scheme = scheme;
        controller.HttpContext.Request.Host = new HostString(apiHost);

        await controller.Login(new AuthController.Credentials(user.Email, "Correct-Horse-1!"));
        return controller.HttpContext.Response;
    }
}
