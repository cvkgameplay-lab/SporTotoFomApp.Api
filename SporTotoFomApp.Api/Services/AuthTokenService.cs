using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SporTotoFomApp.Api.Data;

namespace SporTotoFomApp.Api.Services;

public sealed class AuthTokenService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IConfiguration _configuration;

    public AuthTokenService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public string CreateToken(UserAccount user)
    {
        var payload = new AuthTokenPayload(
            user.Id,
            user.Email,
            user.DisplayName,
            user.Tier,
            DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            DateTimeOffset.UtcNow.AddDays(GetLifetimeDays()).ToUnixTimeSeconds());
        var payloadJson = JsonSerializer.Serialize(payload, JsonOptions);
        var payloadPart = Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));
        var signaturePart = Base64UrlEncode(Sign(payloadPart));

        return $"spm.{payloadPart}.{signaturePart}";
    }

    public bool TryValidate(string? token, out AuthenticatedUser user)
    {
        user = default!;
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var parts = token.Trim().Split('.');
        if (parts.Length != 3 || parts[0] != "spm")
        {
            return false;
        }

        var expectedSignature = Sign(parts[1]);
        var actualSignature = Base64UrlDecode(parts[2]);
        if (!CryptographicOperations.FixedTimeEquals(expectedSignature, actualSignature))
        {
            return false;
        }

        var payloadJson = Encoding.UTF8.GetString(Base64UrlDecode(parts[1]));
        var payload = JsonSerializer.Deserialize<AuthTokenPayload>(payloadJson, JsonOptions);
        if (payload == null ||
            payload.ExpiresAtUnix <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
        {
            return false;
        }

        user = new AuthenticatedUser(
            payload.UserId,
            payload.Email,
            payload.DisplayName,
            UserAccountRepository.NormalizeTier(payload.Tier));
        return true;
    }

    private byte[] Sign(string payloadPart)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(GetSecret()));
        return hmac.ComputeHash(Encoding.UTF8.GetBytes(payloadPart));
    }

    private string GetSecret()
    {
        return _configuration["SportotoProMax:AuthTokenSecret"] ??
            _configuration["Authentication:TokenSecret"] ??
            "sportotopromax-development-token-secret-change-me";
    }

    private int GetLifetimeDays()
    {
        return int.TryParse(_configuration["SportotoProMax:AuthTokenLifetimeDays"], out var days)
            ? Math.Clamp(days, 1, 90)
            : 14;
    }

    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static byte[] Base64UrlDecode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '=');
        return Convert.FromBase64String(padded);
    }
}

public sealed record AuthenticatedUser(
    int UserId,
    string Email,
    string? DisplayName,
    string Tier);

public sealed record AuthTokenPayload(
    int UserId,
    string Email,
    string? DisplayName,
    string Tier,
    long IssuedAtUnix,
    long ExpiresAtUnix);
