using Microsoft.Data.Sqlite;

namespace ProofCV.Tests.TestSupport;

// ======[ TestDb ]=========  SQLite in-memory. Keep the connection open for the lifetime of the context.
public sealed class TestDb : IDisposable
{
    public SqliteConnection Connection { get; } = new("DataSource=:memory:");
    public FakeClock Clock { get; } = new();
    public DbContextOptions<AppDbContext> Options { get; }

    public TestDb()
    {
        Connection.Open();
        Options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(Connection).Options;
        using var ctx = NewContext();
        ctx.Database.EnsureCreated();
    }

    public AppDbContext NewContext() => new(Options, Clock);
    public void Dispose() => Connection.Dispose();
}
