---
name: add-persistence
description: Use when changing EF Core + PostgreSQL persistence (DbContext, Fluent API mapping, repositories, migrations, seed data, database tests).
---

# Add persistence

Location: `src/App/ReqMapper.Infrastructure/Persistence/`. Decision record:
[ADR 0019](../../../docs/adr/0019-postgresql-on-localhost-for-the-app-database.md).

Prerequisite for running the app and the database tests: PostgreSQL on localhost, started from the
repository root with `docker compose up -d --wait`.

## 1. Packages (first time only)

Pinned in `Directory.Packages.props`: Npgsql provider in Infrastructure, EF Design in the Api
(`PrivateAssets="all"`), `dotnet-ef` in the local tool manifest. Detail: [reference/dbcontext-and-startup.md](reference/dbcontext-and-startup.md).

## 2. DbContext

`ReqMapperDbContext` with `UseNpgsql`, no `EnableRetryOnFailure`; `PersistenceOptions`
(`Persistence:ConnectionString`, `Persistence:SeedSampleTeam`) validated on start; no connection
string in `appsettings.json`. Detail: [reference/dbcontext-and-startup.md](reference/dbcontext-and-startup.md).

## 3. Configuration per entity: `Configurations/<Entity>Configuration.cs`

- `internal sealed class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMember>`.
- Strongly typed IDs and value objects via `HasConversion` or `ComplexProperty`; owned
  collections via `OwnsMany`; backing fields via `Navigation(...).UsePropertyAccessMode(Field)`.
- Explicit max lengths, required flags, indexes, and unique constraints that mirror domain rules.
- Type mapping on PostgreSQL:
  - IDs (`Guid` behind a strongly typed ID): `uuid`.
  - Hours (`decimal`): `numeric` with the precision the plan names, for example `numeric(p,2)`
    for the two-decimals rule. Read the exact column type from the plan; never choose a
    precision yourself, because the column and the Domain rule must agree.
  - Ordered child collections: an explicit `Position` `integer` column, because PostgreSQL
    returns rows in no guaranteed order. Load with `OrderBy(Position)`.
- Never put attributes on Domain types.

## 4. Repositories: `Repositories/<Name>Repository.cs`

- Implement the port declared in `ReqMapper.Application.Contracts/Repositories/<Feature>/` (e.g. `ITeamMemberRepository`; Infrastructure never references Application) with only the
  members the use cases need. No generic repository.
- Reads: `AsNoTracking()`, project to what is needed. Writes: load aggregate, call domain
  methods, `SaveChangesAsync(cancellationToken)`. Pass the `CancellationToken` everywhere.
- Ordering that users see stays in C# (the handler), so PostgreSQL collation never decides it.

## 5. Migrations, startup and seed data

```
dotnet tool restore
dotnet ef migrations add <PascalCaseName> --project src/App/ReqMapper.Infrastructure --startup-project src/App/ReqMapper.Api --output-dir Persistence/Migrations
```

Applied at startup by `DatabaseInitializer`; never hand-edit migrations or the snapshot (remove
and regenerate). Seeding signal, seed data and the unreachable-database failure:
[reference/dbcontext-and-startup.md](reference/dbcontext-and-startup.md).

## 6. Registration

In `Infrastructure/DependencyInjection.cs`: `PersistenceOptions` (validated on start),
`AddDbContext` (scoped), `DatabaseInitializer` (as an `IHostedService`, awaited in
`StartAsync`), the seeder, and each repository (scoped), explicitly.

## 7. Tests: `tests/ReqMapper.Infrastructure.Tests/Persistence/`

Follow [the PostgreSQL test rules](../write-backend-tests/reference/postgres-tests.md): one
throwaway migrated database per class, a fresh owner per test, never `EnsureCreated`, never skip.

## Verify

PostgreSQL is running (`docker compose up -d --wait`); build and tests green;
`dotnet ef migrations list` shows the new migration.
