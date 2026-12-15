using System.Security.Cryptography;
using System.Text;
using QRCoder;
using SupportBot.Auth;
using SupportBot.Data;
using SupportBot.Web;

namespace SupportBot.Api;

/// <summary>
/// Lokal autentifikatsiya API: login (birinchi kirishda parol o'rnatiladi), 2FA va operator qo'shish.
/// </summary>
public static class AuthEndpoints
{
    private const string Issuer = "TelegramAssistant";

    public sealed record LoginRequest(string Username, string Password, string? TotpCode);
    public sealed record Enable2FaRequest(string Secret, string Code);
    public sealed record Disable2FaRequest(string Code);
    public sealed record CreateOperatorRequest(string Username, string FullName, string PlatformRole = "operator");

    public static void MapAuthEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/auth").WithTags("auth");

        group.MapPost("/login", LoginAsync).AcceptsJson<LoginRequest>();
        group.MapGet("/2fa/generate", Generate2FaAsync);
        group.MapPost("/2fa/enable", Enable2FaAsync).AcceptsJson<Enable2FaRequest>();
        group.MapPost("/2fa/disable", Disable2FaAsync).AcceptsJson<Disable2FaRequest>();
        group.MapGet("/me", async (HttpContext context, AuthService auth) =>
            Results.Ok(await auth.GetCurrentUserAsync(context)));
        group.MapGet("/logout", (HttpContext context) =>
        {
            context.Response.Cookies.Delete(Config.JwtCookieName, new CookieOptions { Path = "/" });
            return Results.Ok(new { message = "Logged out", redirect_url = "/" });
        });
        group.MapPost("/operators", CreateOperatorAsync).AcceptsJson<CreateOperatorRequest>();
    }

    /// <summary>Parolni SHA-256 bilan heshlash (mavjud bazadagi parollar bilan mos).</summary>
    private static string HashPassword(string password) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(password)));

    private static async Task<IResult> LoginAsync(HttpContext context, Database db)
    {
        var request = new RequestValidator();
        await request.ReadBodyAsync(context.Request);
        var body = new LoginRequest(
            request.Text("username"), request.Text("password"), request.TextOrNull("totp_code"));
        request.ThrowIfInvalid();

        var user = await db.GetOperatorByUsernameAsync(body.Username);
        if (user is not { IsActive: not (null or 0) })
            throw new ApiException(StatusCodes.Status401Unauthorized, "Login yoki parol noto'g'ri");

        if (string.IsNullOrEmpty(user.PasswordHash))
        {
            // Birinchi marta kirish: parolni saqlab qolamiz
            await db.UpdateOperatorPasswordAsync(user.Id, HashPassword(body.Password));
        }
        else if (HashPassword(body.Password) != user.PasswordHash)
        {
            throw new ApiException(StatusCodes.Status401Unauthorized, "Login yoki parol noto'g'ri");
        }

        if (!string.IsNullOrEmpty(user.TotpSecret))
        {
            // Frontend require_2fa ni ko'rib, kod so'raydi
            if (string.IsNullOrEmpty(body.TotpCode))
                return Results.Json(
                    new { detail = "2FA kodi kiritilishi shart", require_2fa = true },
                    statusCode: StatusCodes.Status401Unauthorized);

            if (!Totp.Verify(user.TotpSecret, body.TotpCode))
                throw new ApiException(StatusCodes.Status401Unauthorized, "2FA kodi noto'g'ri");
        }

        await db.UpdateOperatorLastLoginAsync(user.Id);

        var accessToken = JwtTokens.Create(user.Username);
        context.Response.Cookies.Append(Config.JwtCookieName, accessToken, new CookieOptions
        {
            HttpOnly = true,
            MaxAge = TimeSpan.FromHours(Config.JwtExpirationHours),
            Path = "/",
            SameSite = SameSiteMode.Lax,
            Secure = false, // HTTPS bo'lmasa ham ishlaydi
        });
        return Results.Ok(new { message = "Muvaffaqiyatli", access_token = accessToken });
    }

    /// <summary>QR kod va yangi TOTP secret generatsiya qilish (sozlash uchun).</summary>
    private static async Task<IResult> Generate2FaAsync(HttpContext context, AuthService auth)
    {
        var user = await auth.GetCurrentUserAsync(context);
        if (user.Has2Fa) throw new ApiException(StatusCodes.Status400BadRequest, "2FA allaqachon yoqilgan");

        var secret = Totp.GenerateSecret();
        using var qr = QRCodeGenerator.GenerateQrCode(
            Totp.ProvisioningUri(secret, user.Username, Issuer), QRCodeGenerator.ECCLevel.M);
        using var png = new PngByteQRCode(qr);

        return Results.Ok(new
        {
            secret,
            qr_code_base64 = $"data:image/png;base64,{Convert.ToBase64String(png.GetGraphic(10))}",
        });
    }

    /// <summary>Kodni tekshirib 2FA ni saqlash.</summary>
    private static async Task<IResult> Enable2FaAsync(HttpContext context, AuthService auth, Database db)
    {
        var user = await auth.GetCurrentUserAsync(context);

        var request = new RequestValidator();
        await request.ReadBodyAsync(context.Request);
        var body = new Enable2FaRequest(request.Text("secret"), request.Text("code"));
        request.ThrowIfInvalid();

        if (user.Has2Fa) throw new ApiException(StatusCodes.Status400BadRequest, "2FA allaqachon yoqilgan");
        if (!Totp.Verify(body.Secret, body.Code))
            throw new ApiException(StatusCodes.Status400BadRequest, "Kod noto'g'ri");

        await db.UpdateOperatorTotpSecretAsync(user.Id, body.Secret);
        return Results.Ok(new { message = "2FA muvaffaqiyatli yoqildi" });
    }

    /// <summary>2FA ni o'chirish (avval kod tasdiqlanishi kerak).</summary>
    private static async Task<IResult> Disable2FaAsync(HttpContext context, AuthService auth, Database db)
    {
        var user = await auth.GetCurrentUserAsync(context);

        var request = new RequestValidator();
        await request.ReadBodyAsync(context.Request);
        var body = new Disable2FaRequest(request.Text("code"));
        request.ThrowIfInvalid();

        var totpSecret = (await db.GetOperatorByUsernameAsync(user.Username))?.TotpSecret;
        if (!user.Has2Fa || string.IsNullOrEmpty(totpSecret))
            throw new ApiException(StatusCodes.Status400BadRequest, "2FA yoqilmagan");
        if (!Totp.Verify(totpSecret, body.Code))
            throw new ApiException(StatusCodes.Status400BadRequest, "Kod noto'g'ri");

        await db.UpdateOperatorTotpSecretAsync(user.Id, null);
        return Results.Ok(new { message = "2FA o'chirildi" });
    }

    /// <summary>(Admin) Yangi operator qo'shish. Parol va 2FA bo'sh saqlanadi.</summary>
    private static async Task<IResult> CreateOperatorAsync(HttpContext context, AuthService auth, Database db)
    {
        await auth.RequireAdminAsync(context);

        var request = new RequestValidator();
        await request.ReadBodyAsync(context.Request);
        var body = new CreateOperatorRequest(
            request.Text("username"), request.Text("full_name"), request.Text("platform_role", "operator"));
        request.ThrowIfInvalid();

        var created = await db.CreateOperatorAsync(body.Username, body.FullName, body.PlatformRole);
        return Results.Ok(new { message = "Operator yaratildi", @operator = created });
    }
}
