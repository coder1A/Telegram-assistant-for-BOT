using SupportBot.Auth;
using SupportBot.Data;
using SupportBot.Web;

namespace SupportBot.Api;

/// <summary>Sozlamalar API: FAQ, bayramlar, tayyor javoblar, operatorlar. O'zgartirish faqat adminga.</summary>
public static class SettingsEndpoints
{
    public sealed record FaqRequest(string Text);
    public sealed record HolidayRequest(string Date, string Name);
    public sealed record CannedResponseRequest(string Title, string Text, string Category = "");

    public static void MapSettingsEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/settings").WithTags("settings");
        var logger = routes.ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger("SupportBot.Api.Settings");

        // ---- FAQ ----

        group.MapGet("/faq", async (HttpContext context, AuthService auth, Database db) =>
        {
            await auth.GetCurrentUserAsync(context);
            return Results.Ok(new { faq_text = await db.GetFaqTextAsync() });
        });

        group.MapPut("/faq", async (HttpContext context, AuthService auth, Database db) =>
        {
            var admin = await auth.RequireAdminAsync(context);

            var request = new RequestValidator();
            await request.ReadBodyAsync(context.Request);
            var body = new FaqRequest(request.Text("text"));
            request.ThrowIfInvalid();

            var text = body.Text.Trim();
            if (text.Length == 0)
                throw new ApiException(
                    StatusCodes.Status400BadRequest, "Matn bo'sh bo'lishi mumkin emas");

            await db.SetFaqTextAsync(text);
            logger.LogInformation("FAQ updated by {Admin}", admin.Username);
            return Results.Ok(new { success = true });
        }).AcceptsJson<FaqRequest>();

        // ---- Bayramlar ----

        group.MapGet("/holidays", async (HttpContext context, AuthService auth, Database db) =>
        {
            await auth.GetCurrentUserAsync(context);
            return Results.Ok(new { holidays = await db.GetHolidaysAsync() });
        });

        group.MapPost("/holidays", async (HttpContext context, AuthService auth, Database db) =>
        {
            var admin = await auth.RequireAdminAsync(context);

            var request = new RequestValidator();
            await request.ReadBodyAsync(context.Request);
            var body = new HolidayRequest(request.Text("date"), request.Text("name"));
            request.ThrowIfInvalid();

            if (!await db.AddHolidayAsync(body.Date, body.Name))
                throw new ApiException(StatusCodes.Status409Conflict, "Bu sana allaqachon mavjud");

            logger.LogInformation("Holiday added: {Date} by {Admin}", body.Date, admin.Username);
            return Results.Ok(new { success = true });
        }).AcceptsJson<HolidayRequest>();

        group.MapDelete("/holidays/{date_str}", async (
            string date_str, HttpContext context, AuthService auth, Database db) =>
        {
            await auth.RequireAdminAsync(context);
            return await db.RemoveHolidayAsync(date_str)
                ? Results.Ok(new { success = true })
                : throw new ApiException(StatusCodes.Status404NotFound, "Sana topilmadi");
        });

        // ---- Tayyor javoblar ----

        group.MapGet("/canned-responses", async (HttpContext context, AuthService auth, Database db) =>
        {
            await auth.GetCurrentUserAsync(context);
            return Results.Ok(new { responses = await db.GetCannedResponsesAsync() });
        });

        group.MapPost("/canned-responses", async (HttpContext context, AuthService auth, Database db) =>
        {
            var admin = await auth.RequireAdminAsync(context);

            var request = new RequestValidator();
            await request.ReadBodyAsync(context.Request);
            var body = new CannedResponseRequest(
                request.Text("title"), request.Text("text"), request.Text("category", ""));
            request.ThrowIfInvalid();

            var id = await db.CreateCannedResponseAsync(body.Title, body.Text, body.Category);
            logger.LogInformation("Canned response created: {Title} by {Admin}", body.Title, admin.Username);
            return Results.Ok(new { success = true, id });
        }).AcceptsJson<CannedResponseRequest>();

        group.MapDelete("/canned-responses/{response_id}", async (
            string response_id, HttpContext context, AuthService auth, Database db) =>
        {
            await auth.RequireAdminAsync(context);

            var request = new RequestValidator();
            var id = request.Path("response_id", response_id);
            request.ThrowIfInvalid();

            return await db.DeleteCannedResponseAsync(id)
                ? Results.Ok(new { success = true })
                : throw new ApiException(StatusCodes.Status404NotFound, "Javob topilmadi");
        });

        // ---- Operatorlar ----

        group.MapGet("/operators", async (HttpContext context, AuthService auth, Database db) =>
        {
            await auth.RequireAdminAsync(context);
            return Results.Ok(new { operators = await db.GetAllOperatorsAsync() });
        });
    }
}
