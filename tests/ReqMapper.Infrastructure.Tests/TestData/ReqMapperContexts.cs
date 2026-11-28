using Microsoft.EntityFrameworkCore;
using ReqMapper.Domain.Ownership;
using ReqMapper.Infrastructure.Persistence;

namespace ReqMapper.Infrastructure.Tests.TestData;

internal static class ReqMapperContexts
{
    private const string ModelOnlyConnectionString = "Host=localhost;Database=model_only";

    /// <summary>A context on a real database. Every context is its own unit of work.</summary>
    public static ReqMapperDbContext Create(string connectionString, UserId owner)
    {
        DbContextOptions<ReqMapperDbContext> options = new DbContextOptionsBuilder<ReqMapperDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new ReqMapperDbContext(options, TestOwners.CurrentUser(owner));
    }

    /// <summary>
    /// A context for tests that only read the model. The connection string is never used: nothing
    /// here opens a connection, so no server is needed.
    /// </summary>
    public static ReqMapperDbContext CreateWithoutServer() => Create(ModelOnlyConnectionString, TestOwners.Alice);
}
