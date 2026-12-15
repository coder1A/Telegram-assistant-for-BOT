using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace SupportBot.Auth;

/// <summary>TOTP (RFC 6238): SHA-1, 6 xonali kod, 30 soniyalik oyna - Google Authenticator bilan mos.</summary>
public static class Totp
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int SecretLength = 32;
    private const int StepSeconds = 30;

    public static string GenerateSecret() => RandomNumberGenerator.GetString(Alphabet, SecretLength);

    public static string ProvisioningUri(string secret, string username, string issuer) =>
        $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(username)}" +
        $"?secret={secret}&issuer={Uri.EscapeDataString(issuer)}";

    public static bool Verify(string secret, string code)
    {
        var expected = CodeAt(secret, DateTimeOffset.UtcNow.ToUnixTimeSeconds() / StepSeconds);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(code));
    }

    private static string CodeAt(string secret, long counter)
    {
        Span<byte> message = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(message, counter);

        var hash = HMACSHA1.HashData(DecodeBase32(secret), message);
        var offset = hash[^1] & 0x0F;
        var number = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset, 4)) & 0x7FFFFFFF;
        return (number % 1_000_000).ToString("D6");
    }

    private static byte[] DecodeBase32(string text)
    {
        var bytes = new List<byte>(text.Length * 5 / 8);
        int buffer = 0, bits = 0;
        foreach (var c in text.TrimEnd('=').ToUpperInvariant())
        {
            var value = Alphabet.IndexOf(c);
            if (value < 0) throw new FormatException("Non-base32 digit found");

            buffer = ((buffer << 5) | value) & 0xFFFF;
            bits += 5;
            if (bits < 8) continue;

            bits -= 8;
            bytes.Add((byte)(buffer >> bits));
        }
        return [.. bytes];
    }
}
