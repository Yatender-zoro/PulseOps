using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Moq;
using PulseOps.Api.Authentication;
using PulseOps.Api.Controllers;
using PulseOps.Application.Interfaces;
using PulseOps.Domain.Entities;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Xunit;

namespace PulseOps.Tests;

public sealed class JwtConfigurationTests
{
    [Fact]
    public async Task Login_token_validates_when_optional_issuer_and_audience_are_not_configured()
    {
        const string signingKey = "test-signing-key-with-more-than-32-bytes";
        var user = User.Create("jwt@example.test", "password-hash");
        var users = new Mock<IUserRepository>();
        users.Setup(repository => repository.GetByEmailAsync(user.Email)).ReturnsAsync(user);
        users.Setup(repository => repository.AddRefreshTokenAsync(It.IsAny<RefreshToken>())).Returns(Task.CompletedTask);
        var hasher = new Mock<IPasswordHasher<User>>();
        hasher.Setup(service => service.VerifyHashedPassword(user, user.PasswordHash, "Correct-Horse-1!"))
            .Returns(PasswordVerificationResult.Success);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = signingKey
        }).Build();
        var controller = new AuthController(users.Object, configuration, hasher.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var response = Assert.IsType<OkObjectResult>(await controller.Login(
            new AuthController.Credentials(user.Email, "Correct-Horse-1!")));
        var accessToken = (string)response.Value!.GetType().GetProperty("accessToken")!.GetValue(response.Value)!;
        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = JwtConfigurationDefaults.Issuer,
            ValidateAudience = true,
            ValidAudience = JwtConfigurationDefaults.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        var principal = new JwtSecurityTokenHandler().ValidateToken(accessToken, validationParameters, out _);
        Assert.Equal(user.Id.ToString(), principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value);
    }
}
