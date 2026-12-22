using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace RoomBooking.Tests;

/// <summary>Runs the app on a new database, which is dropped after the tests.</summary>
public class AppFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string serverUrl = Environment.GetEnvironmentVariable("TEST_DATABASE_URL")
        ?? "postgres://postgres:postgres@localhost:5432/postgres";
    private readonly string database = $"test_{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("DATABASE_URL", new UriBuilder(serverUrl) { Path = database }.Uri.AbsoluteUri);
        builder.UseSetting("ADMIN_USER_ID", "admin");
    }

    /// <summary>A browser of the person with this user id, or of a visitor who has not signed in.</summary>
    public HttpClient Browser(string? userId = null)
    {
        var client = CreateClient(new() { AllowAutoRedirect = false });
        if (userId is not null)
        {
            client.DefaultRequestHeaders.Add("X-SmallRun-User-Id", userId);
            client.DefaultRequestHeaders.Add("X-SmallRun-User-Name", $"Name of {userId}");
        }
        return client;
    }

    public Task InitializeAsync() => OnServerAsync($"CREATE DATABASE {database}");

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await OnServerAsync($"DROP DATABASE {database} WITH (FORCE)");
    }

    private async Task OnServerAsync(string sql)
    {
        await using var server = NpgsqlDataSource.Create(BookingStore.ConnectionString(serverUrl));
        await using var command = server.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }
}

public static class BrowserExtensions
{
    /// <summary>The antiforgery token of the home page, which only a signed-in person's forms have.</summary>
    public static async Task<string> TokenAsync(this HttpClient browser) =>
        Regex.Match(await browser.GetStringAsync("/"),
            "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;

    /// <summary>Sends a form of the page, with the token given or a new one.</summary>
    public static async Task<HttpResponseMessage> SubmitAsync(
        this HttpClient browser, string handler, string? token, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = token ?? await browser.TokenAsync();
        return await browser.PostAsync($"/?handler={handler}", new FormUrlEncodedContent(fields));
    }

    public static Task<HttpResponseMessage> SubmitAsync(
        this HttpClient browser, string handler, params (string Name, string Value)[] fields) =>
        browser.SubmitAsync(handler, null, fields.ToDictionary(field => field.Name, field => field.Value));
}
