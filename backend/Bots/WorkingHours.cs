using SupportBot.Data;

namespace SupportBot.Bots;

/// <summary>Ish vaqti: Dushanba-Juma, 09:00-18:00, bayram kunlaridan tashqari.</summary>
public sealed class WorkingHours(Database db)
{
    private static readonly TimeZoneInfo TimeZone = TimeZoneInfo.FindSystemTimeZoneById(Config.TimeZoneId);

    public static DateTimeOffset Now => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZone);

    public async Task<bool> IsOpenAsync()
    {
        var now = Now;
        if (!Config.WorkDays.Contains(now.DayOfWeek)) return false;

        var holidays = await db.GetHolidayDatesAsync();
        if (holidays.Contains(now.ToString("yyyy-MM-dd"))) return false;

        return now.Hour is >= Config.WorkStartHour and < Config.WorkEndHour;
    }
}
