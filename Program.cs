using Npgsql;
using RoomBooking;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls($"http://0.0.0.0:{builder.Configuration["PORT"] ?? "8080"}");

var databaseUrl = builder.Configuration["DATABASE_URL"]
    ?? throw new InvalidOperationException("Set DATABASE_URL, such as postgres://user:password@localhost:5432/name");
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(BookingStore.ConnectionString(databaseUrl)));
builder.Services.AddSingleton<BookingStore>();
builder.Services.AddRazorPages(); // Razor Pages checks the antiforgery token of every POST.

var app = builder.Build();
await app.Services.GetRequiredService<BookingStore>().CreateTablesAsync();

app.UseStaticFiles();
app.MapRazorPages();
app.MapGet("/healthz", async (BookingStore store) =>
{
    await store.PingAsync();
    return "ok";
});
app.Run();
