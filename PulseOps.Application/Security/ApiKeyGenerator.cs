using System.Security.Cryptography;
using System.Text;

namespace PulseOps.Application.Security;

public static class ApiKeyGenerator
{
    public static string Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);

        var key = Convert.ToBase64String(bytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');

        return $"pulseops_live_{key}";
    }

    public static string Hash(string apiKey)
    {
        var bytes = Encoding.UTF8.GetBytes(apiKey);

        var hash = SHA256.HashData(bytes);

        return Convert.ToHexString(hash);
    }
}