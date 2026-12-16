# Dependency evaluation: Day 1 foundation packages

Supports the [Day 1 foundation plan](../plans/day1-foundation.md). Evaluated 2026-11-27 with the
`evaluate-dependency` checklist; the database packages were re-evaluated the same day when the
user chose PostgreSQL over SQLite ([ADR 0019](../adr/0019-postgresql-on-localhost-for-the-app-database.md)). The OpenAI SDK
and `Microsoft.Extensions.AI.OpenAI` are already evaluated in
[openai-compatible-client.md](openai-compatible-client.md); this note covers the rest of what
Day 1 needs, and the version line that makes them fit together.

## Recommendation

| Package | Version | Verdict | Allowed in |
|---|---|---|---|
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.4 | **ADOPT** | Infrastructure (and its tests, Api integration tests through the Infrastructure reference) |
| Npgsql | 10.0.4 | **ADOPT WITH CONDITIONS** | pinned centrally (transitive of the provider); referenced directly only by `tests/PlanForge.Testing.Database` |
| `postgres` Docker image | `18` | **ADOPT** | `compose.yaml` (dev and test server only) |
| Microsoft.EntityFrameworkCore.Design | 10.0.15 | **ADOPT WITH CONDITIONS** | Api only, `PrivateAssets="all"` (design-time only) |
| dotnet-ef (local tool) | 10.0.15 | **ADOPT** | `.config/dotnet-tools.json` |
| Microsoft.Extensions.AI | 10.11.1 | **ADOPT WITH CONDITIONS** | Infrastructure |
| Microsoft.Extensions.Options.ConfigurationExtensions, Microsoft.Extensions.Hosting.Abstractions, Microsoft.Extensions.Http, Microsoft.Extensions.Diagnostics.HealthChecks, Microsoft.Extensions.Logging.Abstractions | 10.0.15 | **ADOPT** | Infrastructure |
| Microsoft.Extensions.TimeProvider.Testing | 10.11.1 | **ADOPT** | test projects only |

## The version line: Microsoft.Extensions.AI* on 10.11.x, not 11.0.x

`Microsoft.Extensions.AI` 11.0.1 depends on `Microsoft.Extensions.DependencyInjection.Abstractions`,
`Logging.Abstractions` and `Caching.Abstractions` **>= 11.0.0**
([NuGet](https://www.nuget.org/packages/Microsoft.Extensions.AI/11.0.1)).
`Directory.Packages.props` pins the runtime packages on 10.0.15 (ADR 0006) with central
transitive pinning on, so 11.0.1 would be a package downgrade error (NU1109) or force the whole
runtime line to 11.x. `Microsoft.Extensions.AI` 10.11.1 needs those packages at >= 10.0.13
([NuGet](https://www.nuget.org/packages/Microsoft.Extensions.AI/10.11.1)), and Microsoft Agent
Framework 1.28.0 needs `Microsoft.Extensions.AI*` >= 10.11.0
([agent-framework-workflows.md](agent-framework-workflows.md)).

Decision: pin **one** version for the family, `Microsoft.Extensions.AI`,
`Microsoft.Extensions.AI.Abstractions` and `Microsoft.Extensions.AI.OpenAI` at **10.11.1**, and
`OpenAI` at 2.15.0 (10.11.1 needs >= 2.14.0,
[NuGet](https://www.nuget.org/packages/Microsoft.Extensions.AI.OpenAI/10.11.1)). This follows
ADR 0010's rule ("pin the version the Microsoft Agent Framework release needs") and keeps ADR
0006's 10.0.x runtime line. Moving to 11.x is one change to `Directory.Packages.props`, made
together with the runtime packages when the solution moves to .NET 11.

## Npgsql.EntityFrameworkCore.PostgreSQL and Npgsql

Re-evaluated 2026-11-27 after the user chose PostgreSQL over SQLite
([ADR 0019](../adr/0019-postgresql-on-localhost-for-the-app-database.md)). It replaces
`Microsoft.EntityFrameworkCore.Sqlite`, which is withdrawn.

```
Package: Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4   Verdict: ADOPT
Need / alternatives: the EF Core provider for PostgreSQL, needed for migrations and ADR 0012's
  global owner query filter. Raw Npgsql would mean hand-written SQL, mapping and migrations.
  There is no Microsoft-shipped PostgreSQL provider; this is the one the EF Core docs list.
Licence: PostgreSQL License, OSI-approved and permissive (BSD/MIT-like)
  (https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL/10.0.4).
Maintenance: Npgsql project (owners roji, Npgsql; github.com/npgsql/efcore.pg); 10.0.x
  servicing about every two months (10.0.1 2026-03, 10.0.2 2026-05, 10.0.3 2026-07, 10.0.4
  2026-11-20); ~579 M downloads.
Compatibility: net10.0 only; depends on Microsoft.EntityFrameworkCore and .Relational
  >= 10.0.15 and < 11.0.0, which is exactly the pinned EF Core line. 11.0.0 needs EF Core 11
  (net11 line) and is rejected under ADR 0006.
Footprint: EF Core and EF Core Relational 10.0.15 (already in the graph through the Design
  package), Npgsql 10.0.4. No native binaries.
Allowed in: PlanForge.Infrastructure; test projects get it through Infrastructure.
Conditions: never in src/Agents/** (DependencyRuleTests forbids `Npgsql` there, in place of
  `Microsoft.Data.Sqlite`); no retrying execution strategy (EnableRetryOnFailure), so a stopped
  server fails at once.
```

```
Package: Npgsql 10.0.4   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: the ADO.NET driver under the provider. The test-support library needs
  NpgsqlConnection directly to CREATE and DROP per-class test databases; EF Core's
  EnsureCreated/EnsureDeleted would hide the database name and cannot drop with FORCE.
Licence: PostgreSQL License (https://www.nuget.org/packages/Npgsql/10.0.4).
Maintenance: Npgsql project; 10.0.4 on 2026-11-20; ~1.2 B downloads.
Compatibility: net10.0; depends on Microsoft.Extensions.Logging.Abstractions >= 10.0.0,
  satisfied by the pinned 10.0.15.
Allowed in: listed in Directory.Packages.props so transitive pinning holds it at the
  provider's version; a direct PackageReference only in tests/PlanForge.Testing.Database.
  Infrastructure uses its types (NpgsqlConnectionStringBuilder, NpgsqlException) through the
  provider's dependency.
```

```
Image: postgres:18 (Docker official image)   Verdict: ADOPT
Need / alternatives: the dev and test server (user decision: Docker Compose, no
  Testcontainers). A native Windows install is per-machine and not reproducible from the repo.
Licence: PostgreSQL License; Docker official image (https://hub.docker.com/_/postgres).
Maintenance: PostgreSQL 18 is the current major with a year of minor releases; the tag
  follows the latest 18.x minor, so security fixes arrive with `docker compose pull`.
Compatibility: Npgsql 10 supports it. From 18 the image's volume is `/var/lib/postgresql`
  (PGDATA is `/var/lib/postgresql/18/docker`); mounting at the old `/data` path does not
  persist or fails (https://github.com/docker-library/postgres/issues/1370).
Conditions: major tag only (`18`), never `latest`; Debian variant, not Alpine, so the default
  libc collation matches most developer machines.
```

## Microsoft.EntityFrameworkCore.Design and dotnet-ef

```
Package: Microsoft.EntityFrameworkCore.Design 10.0.15   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: `dotnet ef migrations add` needs it in the startup project. EnsureCreated
  instead of migrations cannot evolve the schema on Days 2 and 3 without deleting the database.
Licence: MIT. Maintenance: as EF Core.
Compatibility: net10.0.
Footprint: Roslyn workspaces and Humanizer, design-time only; nothing reaches the build output
  with PrivateAssets="all".
Allowed in: PlanForge.Api (the startup project for `dotnet ef`), PrivateAssets="all".
Conditions: Api uses no Microsoft.EntityFrameworkCore type (a DependencyRuleTests rule lands
  with it). The tool is pinned in a local manifest, `.config/dotnet-tools.json`, so
  `dotnet tool restore` gives everyone the same version.
```

The `add-persistence` skill says "reference from Infrastructure only", but its own migration
command uses the Api as the startup project, which needs the Design package. The design-time
reference in the Api, with no EF type used there, resolves that.

## Microsoft.Extensions.AI

```
Package: Microsoft.Extensions.AI 10.11.1   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: ChatClientBuilder with UseLogging() and UseOpenTelemetry(), and
  AddChatClient / AddKeyedChatClient (ADR 0010 wiring). Writing our own logging and tracing
  middleware duplicates the standard one.
Licence: MIT (https://www.nuget.org/packages/Microsoft.Extensions.AI).
Maintenance: Microsoft (dotnet/extensions); 10.11.1 on 2026-11-20, monthly; ~48 M downloads.
Compatibility: net8.0 / netstandard2.0 builds, net10.0 compatible; runtime deps >= 10.0.13.
Footprint: Microsoft.Extensions.AI.Abstractions, Caching/DI/Logging abstractions,
  System.Numerics.Tensors (>= 10.0.13).
Allowed in: PlanForge.Infrastructure. The agents library gets it transitively through MAF
  (Day 4).
Conditions: one version for the whole Microsoft.Extensions.AI* family (above).
```

## Microsoft.Extensions.* platform packages

```
Packages: Microsoft.Extensions.Options.ConfigurationExtensions, .Hosting.Abstractions, .Http,
  .Diagnostics.HealthChecks, .Logging.Abstractions 10.0.15   Verdict: ADOPT
Need / alternatives: BindConfiguration + ValidateOnStart for options, BackgroundService /
  IHostedService for the database initialiser and the endpoint probe, IHttpClientFactory for
  the named LLM HttpClient (the test seam for fake HTTP handlers), IHealthCheck and
  AddHealthChecks().AddCheck<T>(). A FrameworkReference to Microsoft.AspNetCore.App would give
  all of them, but would make Infrastructure an ASP.NET Core project.
Licence: MIT (dotnet/runtime). Maintenance: Microsoft runtime servicing, 10.0.15 on 2026-11-10.
Compatibility: net10.0; all part of the shared framework the Api already runs on, so no new
  binaries ship.
Allowed in: PlanForge.Infrastructure.
Conditions: stay on the 10.0.x line with the other runtime packages (ADR 0006).
```

## Microsoft.Extensions.TimeProvider.Testing

```
Package: Microsoft.Extensions.TimeProvider.Testing 10.11.1   Verdict: ADOPT
Need / alternatives: FakeTimeProvider, which the testing rules already name for code that reads
  TimeProvider (the probe's checked-at time and duration). A hand-written fake is possible but
  this is the standard one.
Licence: MIT (https://www.nuget.org/packages/Microsoft.Extensions.TimeProvider.Testing).
Maintenance: Microsoft (dotnet/extensions); 10.11.1 on 2026-11-20; ~69 M downloads.
Compatibility: net8.0 to net11.0; no dependencies on net10.0.
Allowed in: test projects only.
```

## Not adopted

- **Microsoft.EntityFrameworkCore.Sqlite**: adopted earlier, withdrawn on 2026-11-27 when the
  user chose PostgreSQL ([ADR 0019](../adr/0019-postgresql-on-localhost-for-the-app-database.md)).
- **Testcontainers.PostgreSql**: ruled out by the user; the tests use the local compose server.
- **EFCore.NamingConventions** (snake_case names): table and column names stay as EF Core
  generates them (quoted PascalCase); one fewer package, and the names match the C# types.
- **Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore**: no database check in
  `/health` on Day 1; startup already fails when the database is unreachable.
- **Microsoft.Extensions.Diagnostics.Testing (FakeLogger)**: the "no key in logs" tests need
  only a capturing `ILoggerProvider` of a few lines in the test project's `TestData/`.
- **FluentValidation**: every team member rule is a domain invariant written once in the
  Domain; there is nothing left for a validation library to do.
- **Microsoft.Extensions.Http.Resilience / Polly**: rejected in ADR 0010; the OpenAI SDK
  retries.
