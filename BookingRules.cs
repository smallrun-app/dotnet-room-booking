using System.Globalization;

namespace RoomBooking;

/// <summary>The rules for a booking that need no database. All times are UTC.</summary>
public static class BookingRules
{
    public const int StepMinutes = 15;
    public const int MaxHours = 4;
    public const int MaxDaysAhead = 60;
    public const int MaxTitleLength = 100;
    public const int MaxRoomNameLength = 40;

    /// <summary>Checks the fields of the form. Returns the start and the end, or an error for the person.</summary>
    public static (DateTime Start, DateTime End, string? Error) Check(
        string? title, string? day, string? start, string? end, DateTime now)
    {
        if (!IsValidText(title, MaxTitleLength))
            return Fail($"Enter a title of at most {MaxTitleLength} characters.");
        if (ParseDay(day) is not { } date)
            return Fail("Enter a valid day.");
        if (ParseTime(start) is not { } from || ParseTime(end) is not { } to)
            return Fail("Enter a valid start and end.");
        if (from.TotalMinutes % StepMinutes != 0 || to.TotalMinutes % StepMinutes != 0)
            return Fail($"The start and the end must be in steps of {StepMinutes} minutes.");
        if (to <= from)
            return Fail("The end must be after the start.");
        if (to - from > TimeSpan.FromHours(MaxHours))
            return Fail($"A booking can last at most {MaxHours} hours.");
        if (date > DateOnly.FromDateTime(now).AddDays(MaxDaysAhead))
            return Fail($"You can book at most {MaxDaysAhead} days ahead.");

        var midnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        if (midnight + from < now)
            return Fail("The start is in the past.");
        return (midnight + from, midnight + to, null);
    }

    /// <summary>True for text that is not blank, not too long and has no control characters.</summary>
    public static bool IsValidText(string? text, int maxLength) =>
        !string.IsNullOrWhiteSpace(text) && text.Trim().Length <= maxLength && !text.Any(char.IsControl);

    public static DateOnly? ParseDay(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            && day.Year is >= 2000 and < 3000 ? day : null;

    /// <summary>Reads a time from 00:00 to 24:00, where 24:00 is the end of the day.</summary>
    public static TimeSpan? ParseTime(string? text)
    {
        if (text == "24:00")
            return TimeSpan.FromHours(24);
        return TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time.ToTimeSpan() : null;
    }

    public static string FormatTime(TimeSpan time) => $"{(int)time.TotalHours:00}:{time.Minutes:00}";

    private static (DateTime, DateTime, string?) Fail(string error) => (default, default, error);
}
