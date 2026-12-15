using System.Text.Json.Serialization;
using SupportBot.Data;
using SupportBot.Web;

namespace SupportBot.Auth;

public sealed record CurrentUser(
    long Id,
    string Username,
    string? FullName,
    string? PlatformRole,
    bool IsAdmin,
    [property: JsonPropertyName("has_2fa")] bool Has2Fa,
    long[] AccessibleBotIds);

/// <summary>JWT cookie'dan joriy operatorni aniqlash.</summary>
public sealed class AuthService(Database db)
{
    public async Task<CurrentUser> GetCurrentUserAsync(HttpContext context)
    {
        var token = context.Request.Cookies[Config.JwtCookieName];
        if (string.IsNullOrEmpty(token)) throw Unauthorized("Tizimga kirmagansiz");

        switch (JwtTokens.Validate(token, out var username))
        {
            case TokenStatus.Expired:
                throw Unauthorized("Token muddati tugagan");
            case TokenStatus.Invalid:
                throw Unauthorized("Yaroqsiz token");
        }

        var user = await db.GetOperatorByUsernameAsync(username);
        if (user is not { IsActive: not (null or 0) })
            throw Unauthorized("Foydalanuvchi topilmadi yoki faol emas");

        var isAdmin = user.PlatformRole == "admin";
        return new CurrentUser(
            user.Id, user.Username, user.FullName, user.PlatformRole, isAdmin,
            Has2Fa: !string.IsNullOrEmpty(user.TotpSecret),
            AccessibleBotIds: isAdmin ? [] : await db.GetBotIdsForOperatorAsync(user.Id));
    }

    public async Task<CurrentUser> RequireAdminAsync(
        HttpContext context, string deniedMessage = "Faqat admin ruxsatiga ega")
    {
        var user = await GetCurrentUserAsync(context);
        return user.IsAdmin
            ? user
            : throw new ApiException(StatusCodes.Status403Forbidden, deniedMessage);
    }

    private static ApiException Unauthorized(string detail) =>
        new(StatusCodes.Status401Unauthorized, detail);
}
