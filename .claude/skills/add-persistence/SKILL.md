---
name: add-persistence
description: Backend-dev recipe for ReqMapper persistence with EF Core and PostgreSQL (Npgsql) in ReqMapper.Infrastructure - DbContext setup, Fluent API entity configurations for domain types and value objects, repository implementations of Application ports, migrations, seed data, and integration tests against per-class throwaway databases on the local PostgreSQL server.
context: fork
agent: backend-dev
---

# Add persistence

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Location: `src/App/ReqMapper.Infrastructure/Persistence/`. Decision record:
[ADR 0019](../../../docs/adr/0019-postgresql-on-localhost-for-the-app-database.md).

Prerequisite for running the app and the database tests: PostgreSQL on localhost, started from the
repository root with `docker compose up -d --wait`.

## 1. Packages (first time only)

All versions are pinned in `Directory.Packages.props`.

- `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4, referenced from Infrastructure. `Npgsql` 10.0.4
  is pinned centrally too (transitive pinning, ADR 0006).
- `Microsoft.EntityFrameworkCore.Design` (10.0.x line) referenced from the Api with
  `PrivateAssets="all"`, because the Api is the startup project for `dotnet ef`.
- The `dotnet-ef` tool goes in a local tool manifest (`dotnet new tool-manifest`,
  `dotnet tool install dotnet-ef`).

## 2. DbContext

- `ReqMapperDbContext : DbContext` with `DbSet<>` per aggregate root and
  `modelBuilder.ApplyConfigurationsFromAssembly(typeof(ReqMapperDbContext).Assembly)`.
- Registered with `UseNpgsql(connectionString)`. No `EnableRetryOnFailure`: an unreachable
  database must fail fast and clearly (section 5).
- Options in `Persistence/PersistenceOptions.cs` (`Persistence:ConnectionString`,
  `Persistence:SeedSampleTeam`) with a validator, bound with `ValidateOnStart()`. The validator
  rejects a missing connection string, one `NpgsqlConnectionStringBuilder` cannot parse, or an
  empty `Host` or `Database`; its message never echoes the value.
- Where the connection string comes from:
  - Development: `appsettings.Development.json` (the dev-only compose credentials, not a secret).
  - Everywhere else: user secrets or the `Persistence__ConnectionString` environment variable.
  - `appsettings.json` has **no** connection string.
- `SeedSampleTeam` is false in `appsettings.json` and true in `appsettings.Development.json`.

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

- Implement the port declared in Application (e.g. `ITeamMemberRepository`) with only the
  members the use cases need. No generic repository.
- Reads: `AsNoTracking()`, project to what is needed. Writes: load aggregate, call domain
  methods, `SaveChangesAsync(cancellationToken)`. Pass the `CancellationToken` everywhere.
- Ordering that users see stays in C# (the handler), so PostgreSQL collation never decides it.

## 5. Migrations, startup and seed data

```
dotnet tool restore
dotnet ef migrations add <PascalCaseName> --project src/App/ReqMapper.Infrastructure --startup-project src/App/ReqMapper.Api --output-dir Persistence/Migrations
```

`dotnet ef migrations add` does not connect to the server.

- Migrations are applied at startup by `DatabaseInitializer` (`MigrateAsync`), not by hand.
- Never hand-edit generated migrations or the model snapshot. To change one, remove it
  (`dotnet ef migrations remove`) and regenerate.
- **Seeding signal**: `DatabaseInitializer` reads `GetAppliedMigrationsAsync()` before
  `MigrateAsync`. It seeds, in a new scope, only when that list was empty (this start creates
  the schema), `Persistence:SeedSampleTeam` is true, and the owner has no members. Whether the
  database already existed does not matter. Deleting every member does not bring the samples
  back.
- Demo seed data lives in `Persistence/Seeding/` (`SampleTeamSeeder` plus `SampleTeam`, built
  through the domain factories so it obeys the same rules).
- **Unreachable database**: a connection failure (`NpgsqlException` that is not a
  `PostgresException`) or a rejected login (SQLSTATE `28P01` or `28000`) becomes one exception
  from `DatabaseConnectionFailure`. Its message names host, port, database and user (never the
  password) and gives the command `docker compose up -d --wait`. No retry loop. Other exceptions
  propagate unchanged. The message text is unit-tested without a server.

## 6. Registration

In `Infrastructure/DependencyInjection.cs`: `PersistenceOptions` (validated on start),
`AddDbContext` (scoped), `DatabaseInitializer` (as an `IHostedService`, awaited in
`StartAsync`), the seeder, and each repository (scoped), explicitly.

## 7. Tests: `tests/ReqMapper.Infrastructure.Tests/Persistence/`

Database tests run against the local PostgreSQL server through `tests/ReqMapper.Testing.Database`
(`TestPostgresServer`, `TestDatabase`):

- One throwaway, empty database per test class (`reqmapper_test_<random>`), created at the start
  and dropped (`WITH (FORCE)`) at the end. A class fixture migrates it with `MigrateAsync`.
- `DatabaseInitializerTests` creates its own `TestDatabase` per case.
- Each test creates its data under a **fresh owner** (`UserId`), so the owner filter keeps tests
  in one class from seeing each other's rows. No cleanup between tests.
- Never `EnsureCreated`: tests exercise the real migrated schema. Never skip a database test.
  When the server is down, every database test fails at once with "Database tests failed:
  PostgreSQL is not reachable at ... Start PostgreSQL: docker compose up -d --wait".
- The server is `REQMAPPER_TEST_POSTGRES` when set, otherwise the dev compose server.
- Tests that only read the model (`OwnershipModelTests`, `MigrationTests`) build a context with
  `UseNpgsql(...)` and need no server. Other unit tests never connect.

Then test round-trips, constraints (for example the unique index, SQLSTATE `23505`) and query
behaviour. Create the project if missing and add it to the solution and to the architecture test
allow-list if needed.

## Verify

PostgreSQL is running (`docker compose up -d --wait`); build and tests green;
`dotnet ef migrations list` shows the new migration.
