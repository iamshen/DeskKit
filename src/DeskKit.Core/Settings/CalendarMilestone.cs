using System.Globalization;
using System.Text.Json.Nodes;

namespace DeskKit.Core.Settings;

public sealed record CalendarMilestone(string Title, DateOnly Date, bool Annual)
{
    public const string DateFormat = "yyyy-MM-dd";
    public const int MaxTitleLength = 48;

    public static CalendarMilestone? Read(string directory)
    {
        var calendar = SettingsDocument.Read(directory)["calendar"] as JsonObject;
        if (calendar?["milestone"] is not JsonObject entry ||
            entry["title"] is not JsonValue titleValue || !titleValue.TryGetValue<string>(out string? title) ||
            string.IsNullOrWhiteSpace(title) || title.Length > MaxTitleLength ||
            entry["date"] is not JsonValue dateValue || !dateValue.TryGetValue<string>(out string? text) ||
            !TryReadDate(text, out var date))
            return null;
        bool annual = entry["annual"] is JsonValue value && value.TryGetValue<bool>(out bool enabled) && enabled;
        return new(title, date, annual);
    }

    public static void Save(string directory, CalendarMilestone? milestone)
    {
        if (milestone is not null && (string.IsNullOrWhiteSpace(milestone.Title) || milestone.Title.Length > MaxTitleLength))
            throw new ArgumentException("请输入 1～48 个字符的名称。", nameof(milestone));
        SettingsDocument.Update(directory, document =>
        {
            if (document["calendar"] is null) document["calendar"] = new JsonObject();
            if (document["calendar"] is not JsonObject calendar)
                throw new InvalidDataException("月历设置必须为对象。");
            if (milestone is null)
                calendar.Remove("milestone");
            else
                calendar["milestone"] = new JsonObject
                {
                    ["title"] = milestone.Title,
                    ["date"] = milestone.Date.ToString(DateFormat, CultureInfo.InvariantCulture),
                    ["annual"] = milestone.Annual
                };
        });
    }

    public static bool TryReadDate(string? text, out DateOnly date) =>
        DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    public DateOnly Occurrence(DateOnly today)
    {
        if (!Annual) return Date;
        if (Date >= today) return Date;
        var current = InYear(today.Year);
        return current < today && today.Year < 9999 ? InYear(today.Year + 1) : current;
    }

    private DateOnly InYear(int year) => new(year, Date.Month, Math.Min(Date.Day, DateTime.DaysInMonth(year, Date.Month)));
}
