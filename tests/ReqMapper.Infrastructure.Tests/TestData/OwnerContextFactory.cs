using Microsoft.EntityFrameworkCore;
using ReqMapper.Domain.Ownership;
using ReqMapper.Infrastructure.Persistence;

namespace ReqMapper.Infrastructure.Tests.TestData;

/// <summary>A context factory for one owner on a test database, like the scoped factory the app registers.</summary>
internal sealed class OwnerContextFactory(string connectionString, UserId owner) : IDbContextFactory<ReqMapperDbContext>
{
    public ReqMapperDbContext CreateDbContext() => ReqMapperContexts.Create(connectionString, owner);
}
