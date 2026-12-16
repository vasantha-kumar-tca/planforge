# Packages, DbContext, options, migrations, startup and seeding

Detail for `add-persistence` §1, §2 and §5.

## 1. Packages (first time only)

All versions are pinned in `Directory.Packages.props`.

- `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4, referenced from Infrastructure. `Npgsql` 10.0.4
  is pinned centrally too (transitive pinning, ADR 0006).
- `Microsoft.EntityFrameworkCore.Design` (10.0.x line) referenced from the Api with
  `PrivateAssets="all"`, because the Api is the startup project for `dotnet ef`.
- The `dotnet-ef` tool goes in a local tool manifest (`dotnet new tool-manifest`,
  `dotnet tool install dotnet-ef`).

## 2. DbContext

- `PlanForgeDbContext : DbContext` with `DbSet<>` per aggregate root and
  `modelBuilder.ApplyConfigurationsFromAssembly(typeof(PlanForgeDbContext).Assembly)`.
- Registered with `UseNpgsql(connectionString)`. No `EnableRetryOnFailure`: an unreachable
  database must fail fast and clearly (below).
- Options in `Persistence/PersistenceOptions.cs` (`Persistence:ConnectionString`,
  `Persistence:SeedSampleTeam`) with a validator, bound with `ValidateOnStart()`. The validator
  rejects a missing connection string, one `NpgsqlConnectionStringBuilder` cannot parse, or an
  empty `Host` or `Database`; its message never echoes the value.
- Where the connection string comes from:
  - Development: `appsettings.Development.json` (the dev-only compose credentials, not a secret).
  - Everywhere else: user secrets or the `Persistence__ConnectionString` environment variable.
  - `appsettings.json` has **no** connection string.
- `SeedSampleTeam` is false in `appsettings.json` and true in `appsettings.Development.json`.

## 5. Migrations, startup and seed data

```
dotnet tool restore
dotnet ef migrations add <PascalCaseName> --project src/App/PlanForge.Infrastructure --startup-project src/App/PlanForge.Api --output-dir Persistence/Migrations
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

