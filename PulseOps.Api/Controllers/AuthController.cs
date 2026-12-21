using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using PulseOps.Application.Interfaces;
using PulseOps.Domain.Entities;
using PulseOps.Api.Authentication;

namespace PulseOps.Api.Controllers;

[ApiController, Route("api/auth")]
public sealed class AuthController(IUserRepository users, IConfiguration configuration, IPasswordHasher<User> hasher) : ControllerBase
{
    private const string CookieName = "pulseops.refresh";
    private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(30);

    [HttpPost("register")]
    public async Task<IActionResult> Register(Credentials request)
    {
        if (!ValidEmail(request.Email) || request.Password is null || request.Password.Length < 12 || request.Password.Length > 200)
            return BadRequest(new { message = "Use a valid email and a password between 12 and 200 characters." });
        var email = request.Email.Trim().ToLowerInvariant();
        if (await users.EmailExistsAsync(email)) return Conflict(new { message = "Account could not be created." });
        var user = PulseOps.Domain.Entities.User.Create(email, "pending");
        user.SetPasswordHash(hasher.HashPassword(user, request.Password));
        await users.AddAsync(user);
        return await IssueSession(user, true);
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(Credentials request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password)) return Unauthorized(new { message = "Email or password is incorrect." });
        var user = await users.GetByEmailAsync(request.Email.Trim().ToLowerInvariant());
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
            return Unauthorized(new { message = "Email or password is incorrect." });
        return await IssueSession(user, false);
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh()
    {
        if (!Request.Cookies.TryGetValue(CookieName, out var raw) || string.IsNullOrWhiteSpace(raw)) return Unauthorized();
        var currentHash = Hash(raw);
        var token = await users.GetRefreshTokenAsync(currentHash);
        if (token is null || !token.IsActive(DateTime.UtcNow)) { ClearCookie(); return Unauthorized(); }
        var user = await users.GetByIdAsync(token.UserId);
        if (user is null) { ClearCookie(); return Unauthorized(); }
        var replacement = CreateRefreshToken(user.Id);
        if (!await users.RotateRefreshTokenAsync(currentHash, replacement.entity, DateTime.UtcNow)) { ClearCookie(); return Unauthorized(); }
        SetCookie(replacement.raw);
        return Ok(new { accessToken = CreateAccessToken(user), user = new { user.Id, user.Email } });
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        if (Request.Cookies.TryGetValue(CookieName, out var raw))
        {
            await users.RevokeActiveRefreshTokenAsync(Hash(raw), DateTime.UtcNow);
        }
        ClearCookie(); return NoContent();
    }

    [HttpGet("me"), Microsoft.AspNetCore.Authorization.Authorize]
    public IActionResult Me() => Ok(new { id = User.FindFirstValue(ClaimTypes.NameIdentifier), email = User.FindFirstValue(ClaimTypes.Email) });

    private async Task<IActionResult> IssueSession(User user, bool created)
    {
        var refresh = CreateRefreshToken(user.Id);
        await users.AddRefreshTokenAsync(refresh.entity);
        SetCookie(refresh.raw);
        var body = new { accessToken = CreateAccessToken(user), user = new { user.Id, user.Email } };
        return created ? StatusCode(201, body) : Ok(body);
    }
    private (string raw, RefreshToken entity) CreateRefreshToken(Guid userId)
    {
        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        return (raw, new RefreshToken(userId, Hash(raw), DateTime.UtcNow.Add(RefreshLifetime)));
    }
    private string CreateAccessToken(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"]!));
        var token = new JwtSecurityToken(
            configuration["Jwt:Issuer"] ?? JwtConfigurationDefaults.Issuer,
            configuration["Jwt:Audience"] ?? JwtConfigurationDefaults.Audience,
            new[] { new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Email, user.Email) },
            expires: DateTime.UtcNow.AddMinutes(10), signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
    private void SetCookie(string raw) => Response.Cookies.Append(CookieName, raw, CookieOptions());
    private void ClearCookie() => Response.Cookies.Delete(CookieName, CookieOptions());
    private CookieOptions CookieOptions()
    {
        var frontendOrigin = configuration["Frontend:Origin"];
        var crossSite = Uri.TryCreate(frontendOrigin, UriKind.Absolute, out var frontendUri) &&
            !string.Equals(frontendUri.Host, Request.Host.Host, StringComparison.OrdinalIgnoreCase);
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps || (crossSite && frontendUri!.Scheme == Uri.UriSchemeHttps),
            SameSite = crossSite ? SameSiteMode.None : SameSiteMode.Strict,
            Path = "/api/auth",
            Expires = DateTimeOffset.UtcNow.Add(RefreshLifetime)
        };
    }
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static bool ValidEmail(string? email) => !string.IsNullOrWhiteSpace(email) && email.Length <= 254 && System.Net.Mail.MailAddress.TryCreate(email, out var address) && address.Address == email;
    public sealed record Credentials(string Email, string Password);
}
