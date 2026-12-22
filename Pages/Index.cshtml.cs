using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace RoomBooking.Pages;

public class IndexModel(BookingStore store, IConfiguration config) : PageModel
{
    public DateOnly Day { get; private set; }
    public List<Room> Rooms { get; private set; } = [];
    public ILookup<int, Booking> Bookings { get; private set; } = null!;
    public string? Error { get; private set; }

    // SmallRun signs people in and sends who they are in these headers. It removes the ones a client sends.
    public string? UserId => Header("X-SmallRun-User-Id");
    public string UserName => Header("X-SmallRun-User-Name") ?? Header("X-SmallRun-User-Email") ?? "Someone";
    public bool IsAdmin => UserId is not null && UserId == config["ADMIN_USER_ID"];

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    public Task<IActionResult> OnGetAsync(string? day) => ShowAsync(day);

    public async Task<IActionResult> OnPostBookAsync(int roomId, string? title, string? day, string? start, string? end)
    {
        if (UserId is null)
            return await ShowAsync(day, 401, "Sign in to book a room.");
        var (from, to, error) = BookingRules.Check(title, day, start, end, DateTime.UtcNow);
        if (error is not null)
            return await ShowAsync(day, 400, error);

        return await store.BookAsync(roomId, UserId, UserName, title!.Trim(), from, to) switch
        {
            BookResult.Booked => BackTo(day),
            BookResult.Taken => await ShowAsync(day, 409, "The room is already booked at that time."),
            _ => await ShowAsync(day, 404, "That room does not exist."),
        };
    }

    public async Task<IActionResult> OnPostCancelAsync(long id, string? day)
    {
        if (UserId is null)
            return await ShowAsync(day, 401, "Sign in to cancel a booking.");
        return await store.CancelAsync(id, UserId)
            ? BackTo(day)
            : await ShowAsync(day, 404, "You have no such booking.");
    }

    public async Task<IActionResult> OnPostAddRoomAsync(string? name, string? day)
    {
        if (!IsAdmin)
            return await ShowAsync(day, 403, "Only the admin can add a room.");
        if (!BookingRules.IsValidText(name, BookingRules.MaxRoomNameLength))
            return await ShowAsync(day, 400, $"Enter a room name of at most {BookingRules.MaxRoomNameLength} characters.");
        return await store.AddRoomAsync(name!.Trim())
            ? BackTo(day)
            : await ShowAsync(day, 409, "There is already a room with that name.");
    }

    public async Task<IActionResult> OnPostRemoveRoomAsync(int roomId, string? day)
    {
        if (!IsAdmin)
            return await ShowAsync(day, 403, "Only the admin can remove a room.");
        return await store.RemoveRoomAsync(roomId)
            ? BackTo(day)
            : await ShowAsync(day, 404, "That room does not exist.");
    }

    private async Task<IActionResult> ShowAsync(string? day, int status = 200, string? error = null)
    {
        Day = BookingRules.ParseDay(day) ?? Today;
        Rooms = await store.RoomsAsync();
        Bookings = (await store.BookingsAsync(Day)).ToLookup(booking => booking.RoomId);
        Error = error;
        Response.StatusCode = status;
        return Page();
    }

    private RedirectResult BackTo(string? day) =>
        Redirect($"/?day={BookingRules.ParseDay(day) ?? Today:yyyy-MM-dd}");

    private string? Header(string name) =>
        Request.Headers[name].ToString() is { Length: > 0 } value ? value : null;
}
