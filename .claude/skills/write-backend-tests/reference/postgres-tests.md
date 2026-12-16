# Tests that need PostgreSQL

Shared by `write-backend-tests` and `add-persistence`. Decision record: ADR 0019.

Start the server first: `docker compose up -d --wait`. Only two places need it:
`PlanForge.Infrastructure.Tests` (its database classes, under `Persistence/`) and
`PlanForge.Api.IntegrationTests` (every class, because host start runs `DatabaseInitializer`).
Domain, Application, Agents.Abstractions, Agents and Architecture tests, and every other
Infrastructure test, are unit tests and never connect.

Use `tests/PlanForge.Testing.Database` (`TestPostgresServer`, `TestDatabase`):

- One throwaway, empty database per test class (`planforge_test_<random>`), created at the start
  and dropped (`WITH (FORCE)`) at the end. Infrastructure class fixtures call `MigrateAsync` once
  per class; in Api tests the app's own `DatabaseInitializer` migrates, with
  `Persistence:ConnectionString` pointed at the test database.
- `DatabaseInitializerTests` creates its own `TestDatabase` per case.
- Each test creates its data under a **fresh owner** (`UserId`), so the owner filter keeps tests
  in one class from seeing each other's rows. No cleanup between tests.
- Never `EnsureCreated`: tests exercise the real migrated schema. Never skip, filter out or
  weaken a database test. When the server is down, every database test fails at once with
  "Database tests failed: PostgreSQL is not reachable at ... Start PostgreSQL: docker compose up
  -d --wait".
- The server is `PLANFORGE_TEST_POSTGRES` when set, otherwise the dev compose server.
- Tests that only read the model (`OwnershipModelTests`, `MigrationTests`) build a context with
  `UseNpgsql(...)` and need no server. Other unit tests never connect.

What to test: round-trips, constraints (for example the unique index, SQLSTATE `23505`) and query
behaviour. Create the project if missing and add it to the solution and to the architecture test
allow-list if needed.
