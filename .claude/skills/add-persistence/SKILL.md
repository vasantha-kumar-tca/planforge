---
name: add-persistence
description: Backend-dev recipe for ReqMapper persistence with EF Core and SQLite in ReqMapper.Infrastructure - DbContext setup, Fluent API entity configurations for domain types and value objects, repository implementations of Application ports, migrations, seed data, and integration tests with in-memory SQLite.
context: fork
agent: backend-dev
---

# Add persistence

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Location: `src/App/ReqMapper.Infrastructure/Persistence/`.

## 1. Packages (first time only)

`Microsoft.EntityFrameworkCore.Sqlite` and `Microsoft.EntityFrameworkCore.Design` (10.0.x line)
in `Directory.Packages.props`; reference from Infrastructure only. The `dotnet-ef` tool goes in
a local tool manifest (`dotnet new tool-manifest`, `dotnet tool install dotnet-ef`).

## 2. DbContext

- `ReqMapperDbContext : DbContext` with `DbSet<>` per aggregate root and
  `modelBuilder.ApplyConfigurationsFromAssembly(typeof(ReqMapperDbContext).Assembly)`.
- Connection string from validated options (`PersistenceOptions`), default
  `Data Source=reqmapper.db` (git-ignored).

## 3. Configuration per entity: `Configurations/<Entity>Configuration.cs`

- `internal sealed class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMember>`.
- Strongly typed IDs and value objects via `HasConversion` or `ComplexProperty`; owned
  collections via `OwnsMany`; backing fields via `Navigation(...).UsePropertyAccessMode(Field)`.
- Explicit max lengths, required flags, indexes, and unique constraints that mirror domain rules.
- Never put attributes on Domain types.

## 4. Repositories: `Repositories/<Name>Repository.cs`

- Implement the port declared in Application (e.g. `IResourcePoolRepository`) with only the
  members the use cases need. No generic repository.
- Reads: `AsNoTracking()`, project to what is needed. Writes: load aggregate, call domain
  methods, `SaveChangesAsync(cancellationToken)`. Pass the `CancellationToken` everywhere.

## 5. Migrations and seed data

```
dotnet ef migrations add <PascalCaseName> --project src/App/ReqMapper.Infrastructure --startup-project src/App/ReqMapper.Api --output-dir Persistence/Migrations
```

- Never hand-edit generated migrations or the model snapshot. To change one, remove it
  (`dotnet ef migrations remove`) and regenerate.
- Demo seed data (e.g. the 8–10 sample team members) lives in `Persistence/Seed/` as a seeder
  class run at startup in Development only, idempotent.

## 6. Registration

In `Infrastructure/DependencyInjection.cs`: `AddDbContext` (scoped) and each repository
(scoped), explicitly.

## 7. Tests: `tests/ReqMapper.Infrastructure.Tests/Persistence/`

Use SQLite in-memory (`DataSource=:memory:` with an open connection kept for the test class),
`EnsureCreated`, then test round-trips, constraints and query behaviour. Create the project if
missing and add it to the solution and to the architecture test allow-list if needed.

## Verify

Build and tests green; `dotnet ef migrations list` shows the new migration.
