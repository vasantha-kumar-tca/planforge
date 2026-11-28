# 0019. PostgreSQL on localhost for the app database, with a shared local test server

- **Status**: Accepted (2026-11-27)
- **Date**: 2026-11-27
- **Supersedes in part**: [ADR 0011](0011-large-document-ingestion-pipeline.md) (only where job
  state is stored: PostgreSQL instead of SQLite; the rest of 0011 stands)

## Context

The app database holds the resource pool, skill aliases, projects, documents, plans and workflow
checkpoints. The approved plans used a local SQLite file. **The user decided on 2026-11-27 to
use PostgreSQL instead** (pool, aliases, projects, plans and checkpoints), run on the
developer's machine with Docker Compose, and to test against that same local server, without
Testcontainers. Forces:

- Data must stay on the local machine and the database must listen on localhost only
  ([blueprint](../product/blueprint.md) NFR-6).
- Secrets come from user secrets or environment variables, never from checked-in configuration
  (NFR-7).
- The Stop hook runs `dotnet test --solution ReqMapper.slnx` after every backend change.
  Skipping tests is forbidden (`no-shortcuts.md`), so a stopped server must produce one clear,
  fast failure, and unit tests must not need a server at all.
- Test classes run in parallel, and the two database test assemblies run in parallel too.
- Warnings are errors and package versions are pinned centrally, with transitive pinning
  ([ADR 0006](0006-strict-build-and-sdk.md)).

## Decision

- **Provider**: we use PostgreSQL through `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4
  (needs EF Core >= 10.0.15 and < 11) in Infrastructure, and pin `Npgsql` 10.0.4 centrally
  ([evaluation](../dependencies/day1-foundation-packages.md#npgsqlentityframeworkcorepostgresql-and-npgsql)).
  EF Core migrations stay as they are (Design package in the Api, `PrivateAssets="all"`).
- **Dev server**: a checked-in `compose.yaml` at the repository root starts `postgres:18`,
  bound to `127.0.0.1:5432` only, with a named volume and a `pg_isready` health check.
  `docker compose up -d --wait` (Docker Desktop is a prerequisite) runs once before
  `dotnet run`; `--wait` returns when the server is healthy.
- **Credentials**: the container uses a **dev-only** user and password (`reqmapper` /
  `reqmapper-dev-only`, overridable through `REQMAPPER_POSTGRES_PASSWORD`). The Development
  connection string in `appsettings.Development.json` carries the same value. This is not a
  secret: the server accepts loopback connections only and holds throwaway demo data. The
  checked-in `appsettings.json` has **no** connection string; any other environment supplies
  `Persistence:ConnectionString` through user secrets or `Persistence__ConnectionString`.
- **Startup**: `DatabaseInitializer` applies migrations. When the server is unreachable or
  rejects the login, it throws one exception whose message names host, port, database and user
  (never the password) and says "Start it with `docker compose up -d --wait`". The host does not
  start. There is no retry loop.
- **Tests**: a test-support library, `tests/ReqMapper.Testing.Database`, gives each database
  test class (and each `DatabaseInitializerTests` case) its **own empty database**
  `reqmapper_test_<random>` on the local server, created at the start and dropped
  (`WITH (FORCE)`) at the end. The server address is `REQMAPPER_TEST_POSTGRES` when set,
  otherwise the dev compose server. The first database test in a process checks the server
  once; if it is down, every database test fails at once with "Database tests failed:
  PostgreSQL is not reachable at ... Start PostgreSQL: docker compose up -d --wait". Only
  `ReqMapper.Infrastructure.Tests` (its database classes) and `ReqMapper.Api.IntegrationTests`
  need the server.

## Alternatives considered

- **Keep SQLite**: no server to run, but the user chose PostgreSQL. SQLite stores `decimal` as
  TEXT and has no real server behaviour to test against.
- **Testcontainers**: a fresh container per run with no manual start, but the user ruled it
  out; it also adds a package and makes every run pay container start-up.
- **One test database, recreated once per run**: cheapest on migrations, but parallel classes
  and the two parallel assemblies would share rows and race on the reset.
- **One schema per test class**: one database, but the EF model would need a per-class default
  schema, which fights EF Core's model cache and the real migrations.
- **No password (`trust` authentication)**: nothing in the repository looks like a credential,
  but it teaches a bad pattern in a showcase.
- **Connection string only in user secrets**: purer NFR-7, but a fresh clone would not start
  until each developer sets a value for a local throwaway server.

## Consequences

- Positive: exact `numeric` hours; native `uuid` keys; the tests run against the same engine as
  the app; isolation per class comes from separate databases, and the owner filter isolates
  tests inside a class.
- Negative: Docker Desktop becomes a prerequisite; `dotnet test` needs the server running;
  each database test class pays one migration; crashed runs can leave `reqmapper_test_*`
  databases behind (`docker compose down -v` resets everything).
- Later: pgvector becomes an option for the knowledge base ([ADR 0016](0016-knowledge-base-of-reference-projects.md)
  is not changed by this ADR).
- Enforcement: `DependencyRuleTests` forbid `Npgsql` (in place of `Microsoft.Data.Sqlite`) in
  `src/Agents/**`; a test checks that `appsettings.Development.json` points at the same server
  and user as the test default; `PersistenceOptionsValidator` rejects a missing or unparsable
  connection string at startup; review checks that no password is logged.
