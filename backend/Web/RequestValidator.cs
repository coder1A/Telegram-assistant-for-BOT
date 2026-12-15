using System.Globalization;
using System.Text;
using System.Text.Json;

namespace SupportBot.Web;

/// <summary>
/// So'rov parametrlari va JSON body ni tekshirish. Xatolar FastAPI formatida (422, "detail" ro'yxati)
/// qaytadi - API klientlari uchun shartnoma o'zgarmagan.
/// </summary>
public sealed class RequestValidator
{
    private const string NotAnObject = "Input should be a valid dictionary or object to extract fields from";

    private readonly List<object> _errors = [];
    private JsonElement? _body;

    /// <summary>Path dagi butun sonni o'qish.</summary>
    public long Path(string name, string raw) => ParseInt("path", name, raw);

    /// <summary>Query dagi butun sonni o'qish; berilmagan bo'lsa <paramref name="fallback"/>.</summary>
    public long Query(string name, string? raw, long fallback) =>
        raw is null ? fallback : ParseInt("query", name, raw);

    public long? QueryOrNull(string name, string? raw) =>
        raw is null ? null : ParseInt("query", name, raw);

    /// <summary>JSON body ni o'qiydi. Keyin maydonlar <see cref="Text"/> / <see cref="Int"/> bilan olinadi.</summary>
    public async Task ReadBodyAsync(HttpRequest request)
    {
        using var reader = new StreamReader(request.Body, Encoding.UTF8);
        var raw = await reader.ReadToEndAsync();

        if (raw.Length == 0)
        {
            AddError("missing", ["body"], "Field required", null);
        }
        else if (!string.IsNullOrEmpty(request.ContentType) && !request.HasJsonContentType())
        {
            AddError("model_attributes_type", ["body"], NotAnObject, raw);
        }
        else
        {
            try
            {
                var json = JsonSerializer.Deserialize<JsonElement>(raw);
                if (json.ValueKind == JsonValueKind.Object) _body = json;
                else AddError("model_attributes_type", ["body"], NotAnObject, json);
            }
            catch (JsonException e)
            {
                _errors.Add(new
                {
                    type = "json_invalid",
                    loc = new object[] { "body", e.BytePositionInLine ?? 0 },
                    msg = "JSON decode error",
                    input = new { },
                    ctx = new { error = "Expecting value" },
                });
            }
        }
    }

    /// <summary>Majburiy matn maydoni.</summary>
    public string Text(string name) => TryGetField(name, required: true, out var value) ? ReadText(name, value) : "";

    /// <summary>Ixtiyoriy matn maydoni.</summary>
    public string Text(string name, string fallback) =>
        TryGetField(name, required: false, out var value) ? ReadText(name, value) : fallback;

    /// <summary>Ixtiyoriy matn maydoni; null ham qabul qilinadi.</summary>
    public string? TextOrNull(string name) =>
        TryGetField(name, required: false, out var value) && value.ValueKind != JsonValueKind.Null
            ? ReadText(name, value)
            : null;

    /// <summary>Majburiy butun son maydoni.</summary>
    public long Int(string name) => TryGetField(name, required: true, out var value) ? ReadInt(name, value) : 0;

    /// <summary>Ixtiyoriy butun son maydoni.</summary>
    public long Int(string name, long fallback) =>
        TryGetField(name, required: false, out var value) ? ReadInt(name, value) : fallback;

    /// <summary>Yig'ilgan xatolar bo'lsa 422 qaytaradi.</summary>
    public void ThrowIfInvalid()
    {
        if (_errors.Count > 0)
            throw new ApiException(StatusCodes.Status422UnprocessableEntity, _errors);
    }

    private bool TryGetField(string name, bool required, out JsonElement value)
    {
        value = default;
        if (_body is not { } body) return false; // body xatosi allaqachon yozilgan
        if (body.TryGetProperty(name, out value)) return true;
        if (required) AddError("missing", ["body", name], "Field required", body);
        return false;
    }

    private string ReadText(string name, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.String) return value.GetString()!;
        AddError("string_type", ["body", name], "Input should be a valid string", value);
        return "";
    }

    private long ReadInt(string name, JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                return ParseInt("body", name, value.GetString()!);
            case JsonValueKind.True:
                return 1;
            case JsonValueKind.False:
                return 0;
            case JsonValueKind.Number when value.TryGetInt64(out var number):
                return number;
            case JsonValueKind.Number:
                var real = value.GetDouble();
                if (real == Math.Floor(real) && Math.Abs(real) < long.MaxValue) return (long)real;
                AddError("int_from_float", ["body", name],
                    "Input should be a valid integer, got a number with a fractional part", value);
                return 0;
            default:
                AddError("int_type", ["body", name], "Input should be a valid integer", value);
                return 0;
        }
    }

    private long ParseInt(string source, string name, string raw)
    {
        if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)) return value;
        AddError("int_parsing", [source, name],
            "Input should be a valid integer, unable to parse string as an integer", raw);
        return 0;
    }

    private void AddError(string type, object[] loc, string msg, object? input) =>
        _errors.Add(new { type, loc, msg, input });
}

public static class EndpointExtensions
{
    /// <summary>
    /// Body turini OpenAPI uchun e'lon qilish. Content-Type'ni <see cref="RequestValidator"/> tekshiradi,
    /// shuning uchun framework'ning 415 javobi o'chirilgan ("*/*").
    /// </summary>
    public static RouteHandlerBuilder AcceptsJson<T>(this RouteHandlerBuilder builder) where T : notnull =>
        builder.Accepts<T>("application/json", "*/*");
}
