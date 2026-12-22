namespace RoomBooking.Tests;

public class BookingRulesTests
{
    private static readonly DateTime Now = new(2030, 1, 10, 12, 0, 0, DateTimeKind.Utc);

    private static string? ErrorOf(string? title, string? day, string? start, string? end) =>
        BookingRules.Check(title, day, start, end, Now).Error;

    [Fact]
    public void A_valid_booking_gives_its_start_and_end_in_UTC()
    {
        var (start, end, error) = BookingRules.Check("Standup", "2030-01-11", "09:15", "10:00", Now);

        Assert.Null(error);
        Assert.Equal(new DateTime(2030, 1, 11, 9, 15, 0), start);
        Assert.Equal(new DateTime(2030, 1, 11, 10, 0, 0), end);
        Assert.Equal(DateTimeKind.Utc, start.Kind);
    }

    [Theory]
    [InlineData("2030-01-10", "12:00", "12:15")] // starts now
    [InlineData("2030-01-11", "08:00", "12:00")] // exactly 4 hours
    [InlineData("2030-01-11", "20:00", "24:00")] // to the end of the day
    [InlineData("2030-03-11", "09:00", "10:00")] // exactly 60 days ahead
    public void Bookings_at_the_limits_are_allowed(string day, string start, string end) =>
        Assert.Null(ErrorOf("Standup", day, start, end));

    [Theory]
    [InlineData("2030-01-11", "09:10", "10:00", "steps of 15 minutes")]
    [InlineData("2030-01-11", "09:00", "10:05", "steps of 15 minutes")]
    [InlineData("2030-01-11", "10:00", "10:00", "after the start")]
    [InlineData("2030-01-11", "10:00", "09:00", "after the start")]
    [InlineData("2030-01-11", "08:00", "12:15", "at most 4 hours")]
    [InlineData("2030-03-12", "09:00", "10:00", "at most 60 days")]
    [InlineData("2030-01-10", "11:45", "13:00", "in the past")]
    [InlineData("2030-01-09", "13:00", "14:00", "in the past")]
    [InlineData("2030-02-30", "09:00", "10:00", "valid day")]
    [InlineData(null, "09:00", "10:00", "valid day")]
    [InlineData("2030-01-11", "24:15", "25:00", "valid start and end")]
    [InlineData("2030-01-11", null, "10:00", "valid start and end")]
    public void Bookings_outside_the_limits_are_refused(string? day, string? start, string? end, string error) =>
        Assert.Contains(error, ErrorOf("Standup", day, start, end));

    [Fact]
    public void A_title_is_needed_and_has_a_longest_length()
    {
        Assert.Null(ErrorOf(new string('x', 100), "2030-01-11", "09:00", "10:00"));
        foreach (var title in new[] { null, "", "  ", "a\0b", new string('x', 101) })
            Assert.Contains("title", ErrorOf(title, "2030-01-11", "09:00", "10:00"));
    }
}
