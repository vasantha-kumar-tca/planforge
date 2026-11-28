using Microsoft.EntityFrameworkCore;
using ReqMapper.Domain.Ownership;
using ReqMapper.Infrastructure.Persistence;
using ReqMapper.Infrastructure.Tests.TestData;
using ReqMapper.Testing.Database;

namespace ReqMapper.Infrastructure.Tests.Persistence;

/// <summary>
/// One migrated, throwaway PostgreSQL database for a test class (D15). Tests in the class share it
/// and keep apart by using a fresh owner each (see <see cref="TestOwners.Fresh"/>).
/// </summary>
public sealed class PostgresDatabaseFixture : IAsyncLifetime
{
    private TestDatabase? _database;

    private string ConnectionString =>
        (_database ?? throw new InvalidOperationException("The fixture is not initialised.")).ConnectionString;

    public async ValueTask InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync(TestContext.Current.CancellationToken);

        await using ReqMapperDbContext context = CreateContext(TestOwners.Alice);
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }

    /// <summary>A new context (a new unit of work) that sees the data of <paramref name="owner"/> only.</summary>
    public ReqMapperDbContext CreateContext(UserId owner) => ReqMapperContexts.Create(ConnectionString, owner);
}
