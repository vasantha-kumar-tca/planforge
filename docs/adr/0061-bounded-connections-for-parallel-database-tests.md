# 0061. Bounded connections for parallel database tests

- **Status**: Accepted
- **Date**: 2026-12-11
- **Extends**: [ADR 0019](0019-postgresql-on-localhost-for-the-app-database.md) (database tests
  on the local PostgreSQL server)

## Context

`dotnet test --solution PlanForge.slnx` failed now and then with 13 to 33 failures in
`PlanForge.Infrastructure.Tests` and `PlanForge.Api.IntegrationTests`. Each project passed when
run alone. Three independent defects caused it:

1. **Connection exhaustion.** Each database test class creates its own throwaway database
   ([TestDatabase](../../tests/PlanForge.Testing.Database/TestDatabase.cs)), so each class has
   its own Npgsql pool, and Npgsql allows 100 connections per pool. The two projects run up to
   about 22 classes at once against one server, and the compose server allows 100 connections in
   all. An unmodified run peaked at 94 of 100. A server limited to 60 reproduced
   `53300 sorry, too many clients already` (118 failures) and once forced PostgreSQL to restart
   (`57P03 in recovery mode`).
2. **A sweeper test that dropped live databases.**
   `StaleTestDatabaseSweeperTests.Leaves_a_database_that_is_not_a_test_database_alone` swept the
   shared server with "now + 1 year", so every idle test database of another running class looked
   stale and was force-dropped (`3D000 database does not exist`; the server log showed
   `terminating connection due to administrator command`).
3. **A short first-connection timeout.** The shared reachability check in
   [TestPostgresServer](../../tests/PlanForge.Testing.Database/TestPostgresServer.cs) used a 5 s
   connect timeout. Under start-up load it timed out, and every database class in the process
   failed in 0 ms.

A reliable full run matters: the lead verifies the developers' `Checks:` against it, and a flaky
run teaches people to ignore red.

## Decision

- We cap each test database's connection pool at **4** (`MaximumPoolSize` in
  [TestDatabase](../../tests/PlanForge.Testing.Database/TestDatabase.cs)). A test that needs more
  waits for a free connection.
- Both database test projects link one shared runner file,
  [xunit.database.runner.json](../../tests/xunit.database.runner.json), as `xunit.runner.json`:
  `parallelAlgorithm: conservative`, `maxParallelThreads: 6`. Worst case is 2 projects x 6
  classes x 4 connections plus a few admin connections, about 50, half the compose server's 100.
  [compose.yaml](../../compose.yaml) stays unchanged.
- Sweeper tests run against the shared server with the **real current time only**. A test that
  needs a "future" sweep must use its own server or a database name the sweep cannot match.
- The shared reachability check uses a **30 s** connect timeout. It runs once per process and
  covers first-connection type loading; one miss fails the whole run, so it must be generous.
- Any new project with database tests links the shared runner file instead of its own
  `xunit.runner.json`.

## Alternatives considered

- **Raise `max_connections` in compose.yaml**: hides the per-class pool growth instead of
  bounding it, and does not hold on smaller CI or developer servers.
- **One database per test project, shared by its classes**: breaks the isolation that lets each
  class migrate and clean up its own data ([testing standard](../../.claude/rules/testing.md)).
- **Turn off parallel test execution**: correct but makes the full run several times slower for
  no gain over a bounded pool.

## Consequences

- Positive: the full run stays green; connection use has a known ceiling well below the server
  limit; the three failure causes are each named in code comments.
- Negative: classes queue for threads and connections, so the database projects run a little
  slower than unbounded. A future test that holds more than 4 connections at once in one class
  will wait; it must raise the cap here with a reason, not work around it.
- Enforcement: code review. The reviewer checks that a new database test project links
  `xunit.database.runner.json` and that no sweeper test passes a future time to the shared
  server. No automated check exists yet.
