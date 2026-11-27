# 0012. Single user in v1, with an ownership seam for many users later

- **Status**: Accepted
- **Date**: 2026-11-27

## Context

v1 has one user on one machine and no sign-in ([blueprint](../product/blueprint.md) NFR-6,
NFR-8). Later, several users will each have their own pool, projects and plans. Adding
ownership to every table and query after the fact is a risky migration: one forgotten query
leaks another user's data. We want the seam now, without building authentication.

## Decision

- **Domain**: a `UserId` value object. Every aggregate a user owns (team member, skill alias
  group, project, requirements document, plan and its versions) has a required `OwnerId` set in
  its constructor and never changed.
- **The rule for other entities**: an entity that is **queried directly**, not only loaded
  through its aggregate, also carries `OwnerId` (copied from its aggregate when created) and
  gets the filter. `DocumentChunk` is one: the document source adapter streams chunks with its
  own query ([ADR 0011](0011-large-document-ingestion-pipeline.md)). An entity reached only
  through its aggregate's navigation inherits the aggregate's ownership and needs no column.
- **Application**: an `ICurrentUser` port with one member, `UserId Id`. Use cases that create
  aggregates pass `currentUser.Id` as the owner.
- **Infrastructure**: every owned entity has an `OwnerId` column and index. The `DbContext`
  applies an EF Core global query filter `OwnerId == CurrentOwnerId` to each owned entity, so
  reads are scoped without each repository repeating the condition. `CurrentOwnerId` is a
  property of the `DbContext` instance that reads the injected `ICurrentUser`. The filter must
  reference that instance member, never a local value captured in `OnModelCreating`: EF Core
  builds and caches the model once, so a captured value would be the first user's ID for every
  later context ([EF Core docs](https://learn.microsoft.com/ef/core/querying/filters)). The
  owner filters are therefore applied in the `DbContext`'s own `OnModelCreating`, where the
  instance is in scope, not inside the per-entity `IEntityTypeConfiguration` classes.
  v1 registers `SingleUserCurrentUser`, which returns one fixed ID from configuration.
- **Background jobs** have no HTTP request: each ingestion job stores its owner, and the worker
  creates a DI scope whose `ICurrentUser` is that owner (`JobCurrentUser`).
- **Agents library**: unchanged and user-agnostic. Host adapters run inside an owner-scoped DI
  scope, so the data they return through ports is already filtered. Checkpoints are stored with
  the owner of their plan.
- **Later**: sign-in adds an `ICurrentUser` adapter that reads the authenticated principal, plus
  authorization on endpoints. No schema change is needed.

## Alternatives considered

- **No ownership until multi-user**: less code now, but a migration touching every table and
  query later, with a real risk of cross-user leaks.
- **Owner filter written in every repository method**: explicit to read, but one missed `Where`
  is a data leak, and tests must prove it for every query.
- **A database per user**: strong isolation, but heavy for SQLite file handling, migrations and
  backups, and it makes later sharing harder.
- **Add ASP.NET Core Identity now with one account**: delivers auth nobody asked for in v1 and
  adds sign-in friction to every demo.

## Consequences

- Positive: switching to many users means adding auth and an `ICurrentUser` adapter; data is
  already partitioned.
- Negative: a global filter is less visible than a `Where`; newcomers must know it exists
  (documented in the codebase tour). `IgnoreQueryFilters()` must never appear outside
  migrations or admin code.
- Enforcement: an architecture test that every domain aggregate root has an `OwnerId`; a
  persistence test per owned entity (including `DocumentChunk`) that data of another owner is
  not returned, with two contexts for two owners in one test so a cached captured value would
  fail it; review checklist items that `IgnoreQueryFilters()` is not used and that every
  repository or adapter query on an entity without `OwnerId` starts from its aggregate.
