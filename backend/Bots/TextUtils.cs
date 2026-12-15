using System.Text;

namespace SupportBot.Bots;

public static class TextUtils
{
    /// <summary>
    /// Matnni bo'shliqlar bo'yicha ko'pi bilan <paramref name="maxParts"/> qismga ajratish.
    /// Oxirgi qism o'zgarishsiz qoladi (ko'p qatorli matn saqlanadi).
    /// </summary>
    public static List<string> SplitWords(string text, int maxParts)
    {
        var parts = new List<string>();
        var rest = text.TrimStart();
        while (rest.Length > 0)
        {
            var end = parts.Count == maxParts - 1 ? -1 : IndexOfWhiteSpace(rest);
            if (end < 0)
            {
                parts.Add(rest);
                break;
            }
            parts.Add(rest[..end]);
            rest = rest[end..].TrimStart();
        }
        return parts;
    }

    /// <summary>Matnni belgilangan uzunlikka qisqartirish (emoji o'rtasidan kesilmaydi).</summary>
    public static string Truncate(string text, int maxLength)
    {
        var runes = text.EnumerateRunes().ToArray();
        return runes.Length <= maxLength
            ? text
            : string.Concat(runes.Take(maxLength - 3)) + "...";
    }

    private static int IndexOfWhiteSpace(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (char.IsWhiteSpace(text[i])) return i;
        }
        return -1;
    }
}
