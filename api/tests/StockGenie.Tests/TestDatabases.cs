using Microsoft.EntityFrameworkCore;
using Npgsql;
using StockGenie.Api.Data;

[assembly: AssemblyFixture(typeof(StockGenie.Tests.TestDatabases))]

namespace StockGenie.Tests;

/// <summary>
/// Gives every test its own database, copied from a template that is prepared once per run,
/// so test classes can run at the same time without seeing each other's rows.
/// </summary>
public sealed class TestDatabases : IAsyncLifetime
{
    private static readonly string Server =
        Environment.GetEnvironmentVariable("TEST_DATABASE_CONNECTION")
        ?? "Host=localhost;Port=5432;Username=stockgenie;Password=stockgenie;Database=postgres";

    private readonly string _prefix = $"sgt_{Guid.NewGuid():N}"[..16];
    private readonly Lazy<Task<string>> _empty;
    private int _count;

    public TestDatabases() => _empty = new(() => TemplateAsync("empty", _ => Task.CompletedTask));

    public async Task<string> CreateEmptyAsync() => await CopyAsync(await _empty.Value);

    private async Task<string> TemplateAsync(string name, Func<string, Task> fill)
    {
        var database = $"{_prefix}_{name}";
        await ExecuteAsync($"CREATE DATABASE {database}");
        // Unpooled: a template with an open connection cannot be copied.
        var connection = ConnectionTo(database, pooling: false);
        await using (var db = Open(connection))
            await db.Database.MigrateAsync();
        await fill(connection);
        return database;
    }

    private async Task<string> CopyAsync(string template)
    {
        var database = $"{_prefix}_{Interlocked.Increment(ref _count)}";
        await ExecuteAsync($"CREATE DATABASE {database} TEMPLATE {template}");
        return ConnectionTo(database, pooling: true);
    }

    public static Db Open(string connection) => new(new DbContextOptionsBuilder<Db>().UseNpgsql(connection).Options);

    private static string ConnectionTo(string database, bool pooling) =>
        new NpgsqlConnectionStringBuilder(Server) { Database = database, Pooling = pooling, MaxPoolSize = 20 }.ToString();

    private static async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Server);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        var names = new List<string>();
        await using (var connection = new NpgsqlConnection(Server))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT datname FROM pg_database WHERE starts_with(datname, $1)", connection);
            command.Parameters.AddWithValue(_prefix);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                names.Add(reader.GetString(0));
        }
        foreach (var name in names)
            await ExecuteAsync($"DROP DATABASE IF EXISTS {name} WITH (FORCE)");
    }
}
