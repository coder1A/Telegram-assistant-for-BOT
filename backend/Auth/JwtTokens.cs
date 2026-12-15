using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SupportBot.Auth;

public enum TokenStatus
{
    Valid,
    Expired,
    Invalid,
}

/// <summary>
/// HS256 JWT tokenlar. Standart Microsoft kutubxonasi 256 bitdan qisqa kalitlarni rad etadi, loyihadagi
/// mavjud JWT_SECRET lar esa qisqaroq bo'lishi mumkin - shuning uchun token shu yerda imzolanadi.
/// </summary>
public static class JwtTokens
{
    private static readonly string Header =
        Base64Url.EncodeToString("""{"alg":"HS256","typ":"JWT"}"""u8);

    public static string Create(string username)
    {
        var expires = DateTimeOffset.UtcNow.AddHours(Config.JwtExpirationHours).ToUnixTimeSeconds();
        var payload = JsonSerializer.SerializeToUtf8Bytes(new { sub = username, exp = expires });
        var signingInput = $"{Header}.{Base64Url.EncodeToString(payload)}";
        return $"{signingInput}.{Base64Url.EncodeToString(Sign(signingInput))}";
    }

    public static TokenStatus Validate(string token, out string username)
    {
        username = "";
        var parts = token.Split('.');
        if (parts.Length != 3) return TokenStatus.Invalid;

        try
        {
            var header = JsonSerializer.Deserialize<JsonElement>(Base64Url.DecodeFromChars(parts[0]));
            if (header.GetProperty("alg").GetString() != "HS256") return TokenStatus.Invalid;

            var expected = Sign($"{parts[0]}.{parts[1]}");
            if (!CryptographicOperations.FixedTimeEquals(expected, Base64Url.DecodeFromChars(parts[2])))
                return TokenStatus.Invalid;

            var payload = JsonSerializer.Deserialize<JsonElement>(Base64Url.DecodeFromChars(parts[1]));
            if (payload.TryGetProperty("exp", out var exp) &&
                exp.GetInt64() <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                return TokenStatus.Expired;

            if (!payload.TryGetProperty("sub", out var sub) || sub.GetString() is not { } name)
                return TokenStatus.Invalid;

            username = name;
            return TokenStatus.Valid;
        }
        catch (Exception e) when (e is FormatException or JsonException or InvalidOperationException
                                      or KeyNotFoundException)
        {
            return TokenStatus.Invalid;
        }
    }

    private static byte[] Sign(string input) =>
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(Config.JwtSecret), Encoding.UTF8.GetBytes(input));
}
