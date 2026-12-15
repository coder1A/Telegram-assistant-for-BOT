namespace SupportBot.Web;

/// <summary>API xatoligi: klientga {"detail": ...} ko'rinishida qaytadi.</summary>
public sealed class ApiException(int statusCode, object detail) : Exception(detail.ToString())
{
    public int StatusCode { get; } = statusCode;
    public object Detail { get; } = detail;
}

public static class ErrorHandling
{
    /// <summary>Endpointlardagi xatoliklarni yagona JSON formatga o'tkazadi.</summary>
    public static void UseApiErrors(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (ApiException e) when (!context.Response.HasStarted)
            {
                context.Response.StatusCode = e.StatusCode;
                await context.Response.WriteAsJsonAsync(new { detail = e.Detail });
            }
            catch (Exception e) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
            {
                app.Logger.LogError(e, "Unhandled error: {Method} {Path}",
                    context.Request.Method, context.Request.Path);
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                context.Response.ContentType = "text/plain; charset=utf-8";
                await context.Response.WriteAsync("Internal Server Error");
            }
        });

        // Topilmagan manzil va noto'g'ri metod uchun ham JSON javob
        app.UseStatusCodePages(context =>
        {
            var response = context.HttpContext.Response;
            var detail = response.StatusCode switch
            {
                StatusCodes.Status404NotFound => "Not Found",
                StatusCodes.Status405MethodNotAllowed => "Method Not Allowed",
                _ => null,
            };
            return detail is null ? Task.CompletedTask : response.WriteAsJsonAsync(new { detail });
        });
    }
}
