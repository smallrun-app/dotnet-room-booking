using Npgsql;

namespace RoomBooking;

public record Room(int Id, string Name);

public record Booking(long Id, int RoomId, string UserId, string UserName, string Title, DateTime Start, DateTime End);

public enum BookResult { Booked, Taken, NoSuchRoom }

/// <summary>All the SQL of the app.</summary>
public class BookingStore(NpgsqlDataSource db)
{
    // The rooms are added only together with the tables, so a removed room does not come back.
    // The exclusion constraint makes two overlapping bookings of a room impossible. A range of one
    // room id stands in for the id, because a plain integer in it needs the btree_gist extension.
    private const string Schema = """
        DO $$ BEGIN
            IF to_regclass('rooms') IS NULL THEN
                CREATE TABLE rooms (
                    id int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    name text NOT NULL UNIQUE
                );
                CREATE TABLE bookings (
                    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                    room_id int NOT NULL REFERENCES rooms ON DELETE CASCADE,
                    user_id text NOT NULL,
                    user_name text NOT NULL,
                    title text NOT NULL,
                    during tstzrange NOT NULL CHECK (NOT isempty(during)),
                    CONSTRAINT bookings_no_overlap EXCLUDE USING gist
                        (int4range(room_id, room_id, '[]') WITH =, during WITH &&)
                );
                INSERT INTO rooms (name) VALUES ('Oak'), ('Pine'), ('Birch');
            END IF;
        END $$
        """;

    /// <summary>Turns postgres://user:password@host:port/name into what Npgsql reads.</summary>
    public static string ConnectionString(string url)
    {
        var uri = new Uri(url);
        var user = uri.UserInfo.Split(':', 2);
        return new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(user[0]),
            Password = user.Length > 1 ? Uri.UnescapeDataString(user[1]) : null,
            MaxPoolSize = 5, // Each connection costs PostgreSQL memory.
            GssEncryptionMode = GssEncryptionMode.Disable, // No Kerberos library is needed.
        }.ConnectionString;
    }

    /// <summary>Creates the tables, and waits up to 30 seconds for a database that is still starting.</summary>
    public async Task CreateTablesAsync()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await ExecuteAsync(Schema);
                return;
            }
            catch (NpgsqlException e) when (e.IsTransient && attempt < 30)
            {
                await Task.Delay(TimeSpan.FromSeconds(1));
            }
        }
    }

    public Task PingAsync() => ExecuteAsync("SELECT 1");

    public async Task<List<Room>> RoomsAsync()
    {
        await using var command = db.CreateCommand("SELECT id, name FROM rooms ORDER BY id");
        await using var reader = await command.ExecuteReaderAsync();
        var rooms = new List<Room>();
        while (await reader.ReadAsync())
            rooms.Add(new Room(reader.GetInt32(0), reader.GetString(1)));
        return rooms;
    }

    public async Task<List<Booking>> BookingsAsync(DateOnly day)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        await using var command = db.CreateCommand("""
            SELECT id, room_id, user_id, user_name, title, lower(during), upper(during)
            FROM bookings WHERE during && tstzrange($1, $2) ORDER BY lower(during)
            """);
        command.Parameters.AddWithValue(midnight);
        command.Parameters.AddWithValue(midnight.AddDays(1));
        await using var reader = await command.ExecuteReaderAsync();
        var bookings = new List<Booking>();
        while (await reader.ReadAsync())
            bookings.Add(new Booking(reader.GetInt64(0), reader.GetInt32(1), reader.GetString(2),
                reader.GetString(3), reader.GetString(4), reader.GetDateTime(5), reader.GetDateTime(6)));
        return bookings;
    }

    public async Task<BookResult> BookAsync(
        int roomId, string userId, string userName, string title, DateTime start, DateTime end)
    {
        try
        {
            // The lock on the room makes people who book it at once wait for each other, not deadlock.
            var added = await ExecuteAsync("""
                WITH room AS (SELECT id FROM rooms WHERE id = $1 FOR UPDATE)
                INSERT INTO bookings (room_id, user_id, user_name, title, during)
                SELECT id, $2, $3, $4, tstzrange($5, $6) FROM room
                """, roomId, userId, userName, title, start, end);
            return added == 1 ? BookResult.Booked : BookResult.NoSuchRoom;
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ExclusionViolation)
        {
            return BookResult.Taken;
        }
    }

    /// <summary>Cancels a booking only if it is the person's own.</summary>
    public async Task<bool> CancelAsync(long id, string userId) =>
        await ExecuteAsync("DELETE FROM bookings WHERE id = $1 AND user_id = $2", id, userId) == 1;

    public async Task<bool> AddRoomAsync(string name) =>
        await ExecuteAsync("INSERT INTO rooms (name) VALUES ($1) ON CONFLICT (name) DO NOTHING", name) == 1;

    /// <summary>Removes a room together with its bookings.</summary>
    public async Task<bool> RemoveRoomAsync(int id) =>
        await ExecuteAsync("DELETE FROM rooms WHERE id = $1", id) == 1;

    private async Task<int> ExecuteAsync(string sql, params object[] values)
    {
        await using var command = db.CreateCommand(sql);
        foreach (var value in values)
            command.Parameters.AddWithValue(value);
        return await command.ExecuteNonQueryAsync();
    }
}
