using System.Net;
using System.Text.RegularExpressions;

namespace RoomBooking.Tests;

public class AppTests(AppFixture app) : IClassFixture<AppFixture>
{
    private const string Oak = "1", Pine = "2";

    // Each test books on its own day, so that the tests do not meet each other's bookings.
    private static string Day(int ahead) => DateTime.UtcNow.AddDays(ahead).ToString("yyyy-MM-dd");

    private static Task<HttpResponseMessage> BookAsync(
        HttpClient browser, string room, string day, string start, string end, string title = "Standup") =>
        browser.SubmitAsync("Book", ("roomId", room), ("title", title), ("day", day), ("start", start), ("end", end));

    private static Dictionary<string, string> Form(string day) => new()
    {
        ["roomId"] = Oak, ["title"] = "Standup", ["day"] = day, ["start"] = "09:00", ["end"] = "10:00",
    };

    private static async Task<string> BookingIdAsync(HttpClient browser, string day) =>
        Regex.Match(await browser.GetStringAsync($"/?day={day}"), "name=\"id\" value=\"(\\d+)\"").Groups[1].Value;

    [Fact]
    public async Task Bookings_of_a_room_cannot_overlap()
    {
        var (ann, bob, day) = (app.Browser("ann"), app.Browser("bob"), Day(1));

        Assert.Equal(HttpStatusCode.Redirect, (await BookAsync(ann, Oak, day, "09:00", "10:00")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await BookAsync(bob, Oak, day, "09:45", "11:00")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await BookAsync(bob, Oak, day, "09:15", "09:30")).StatusCode);
        // The next booking may start when this one ends, and another room is free.
        Assert.Equal(HttpStatusCode.Redirect, (await BookAsync(bob, Oak, day, "10:00", "11:00")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await BookAsync(bob, Pine, day, "09:00", "10:00")).StatusCode);
    }

    [Fact]
    public async Task Of_people_who_book_at_once_only_one_gets_the_room()
    {
        var answers = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(i => BookAsync(app.Browser($"person{i}"), Oak, Day(2), "09:00", "10:00")));

        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.Redirect);
        Assert.Equal(9, answers.Count(a => a.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Only_a_signed_in_person_sees_who_booked_and_the_title()
    {
        await BookAsync(app.Browser("ann"), Oak, Day(3), "09:00", "10:00", "Secret <b>plan</b>");

        var visitor = await app.Browser().GetStringAsync($"/?day={Day(3)}");
        Assert.Contains("09:00–10:00", WebUtility.HtmlDecode(visitor));
        Assert.Contains("Taken", visitor);
        Assert.Contains("/.smallrun/login?next=", visitor);
        Assert.DoesNotContain("<form", visitor);
        Assert.DoesNotContain("Secret", visitor);
        Assert.DoesNotContain("Name of ann", visitor);

        var bob = await app.Browser("bob").GetStringAsync($"/?day={Day(3)}");
        Assert.Contains("Secret &lt;b&gt;plan&lt;/b&gt;", bob);
        Assert.Contains("Name of ann", bob);
    }

    [Fact]
    public async Task People_can_cancel_only_their_own_bookings()
    {
        var (ann, bob, day) = (app.Browser("ann"), app.Browser("bob"), Day(4));
        await BookAsync(ann, Oak, day, "09:00", "10:00");
        var id = await BookingIdAsync(ann, day);

        Assert.Equal("", await BookingIdAsync(bob, day));
        Assert.Equal(HttpStatusCode.NotFound, (await bob.SubmitAsync("Cancel", ("id", id), ("day", day))).StatusCode);
        Assert.Equal(id, await BookingIdAsync(ann, day));
        Assert.Equal(HttpStatusCode.Redirect, (await ann.SubmitAsync("Cancel", ("id", id), ("day", day))).StatusCode);
        Assert.Equal("", await BookingIdAsync(ann, day));
    }

    [Fact]
    public async Task The_server_checks_the_rules_and_the_sign_in()
    {
        var ann = app.Browser("ann");
        Assert.Equal(HttpStatusCode.BadRequest, (await BookAsync(ann, Oak, Day(5), "09:00", "13:15")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await BookAsync(ann, Oak, Day(61), "09:00", "10:00")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await BookAsync(ann, "999", Day(5), "09:00", "10:00")).StatusCode);

        // The token is valid, but the person is signed out by the time they send the form.
        var token = await ann.TokenAsync();
        ann.DefaultRequestHeaders.Remove("X-SmallRun-User-Id");
        var answer = await ann.SubmitAsync("Book", token, Form(Day(5)));
        Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
    }

    [Fact]
    public async Task A_form_without_the_antiforgery_token_is_refused()
    {
        var answer = await app.Browser("ann").SubmitAsync("Book", "", Form(Day(6)));

        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Contains("Free all day", await app.Browser().GetStringAsync($"/?day={Day(6)}"));
    }

    [Fact]
    public async Task Only_the_admin_adds_and_removes_rooms()
    {
        var (ann, admin) = (app.Browser("ann"), app.Browser("admin"));

        Assert.Equal(HttpStatusCode.Forbidden, (await ann.SubmitAsync("AddRoom", ("name", "Elm"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ann.SubmitAsync("RemoveRoom", ("roomId", Oak))).StatusCode);

        Assert.Equal(HttpStatusCode.Redirect, (await admin.SubmitAsync("AddRoom", ("name", "Elm"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.SubmitAsync("AddRoom", ("name", "Elm"))).StatusCode);
        var page = await admin.GetStringAsync("/");
        var elm = Regex.Match(page, "<option value=\"(\\d+)\">Elm<").Groups[1].Value;
        Assert.Equal(HttpStatusCode.Redirect, (await admin.SubmitAsync("RemoveRoom", ("roomId", elm))).StatusCode);
        Assert.DoesNotContain("Elm", await admin.GetStringAsync("/"));
    }

    [Fact]
    public async Task The_health_check_answers_without_a_signed_in_person() =>
        Assert.Equal("ok", await app.Browser().GetStringAsync("/healthz"));
}
