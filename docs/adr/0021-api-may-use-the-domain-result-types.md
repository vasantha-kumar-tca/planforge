# 0021. The Api may use the Domain's Result types, and nothing else from the Domain

- **Status**: Accepted
- **Date**: 2026-11-28
- **Extends**: [ADR 0001](0001-clean-architecture.md) (the layer table) and
  [ADR 0005](0005-minimal-apis-and-explicit-use-cases.md) (`Result` mapped to ProblemDetails)

## Context

Expected failures are returned as `Result` / `Result<T>` with a list of `ResultError`s
(ADR 0005). The Day 1 plan (D3) puts these types in
[`ReqMapper.Domain/Results/`](../../src/App/ReqMapper.Domain/Results/Result.cs): domain factories
such as `TeamMemberProfile.Create` return them, and the Domain may reference nothing, so the
Domain is the only project both Domain and Application can share. Use cases such as
[`AddTeamMemberHandler`](../../src/App/ReqMapper.Application/ResourcePool/AddTeamMember/AddTeamMemberHandler.cs)
return the same types to their caller.

The caller is the Api. Its endpoints check `IsSuccess`, read `Value`, and pass `Errors` to
[`ResultHttpMapping.ToProblem()`](../../src/App/ReqMapper.Api/Http/ResultHttpMapping.cs), the
one place where `ErrorType` becomes a status code and `ResultError.Target` becomes a camelCase
`errors` key. Touching a member of `Result<T>` makes the compiler record a reference to
`ReqMapper.Domain` in the Api assembly, even without a `using`. The layer table lets the Api
reference only Application and Infrastructure, so `DependencyRuleTests` fails. D3 implied an
Api → Domain reference that the table never allowed.

The forces: keep the clean-architecture boundary meaningful (endpoints must not build entities
or apply rules), keep one `Result` type (no copies that drift), and avoid new projects in a
codebase meant to be read by newcomers.

## Decision

We allow the Api to reference `ReqMapper.Domain`, **limited to the types in the
`ReqMapper.Domain.Results` namespace** (`Result`, `Result<T>`, `ResultError`, `ErrorType`).
These types are the shared error vocabulary of the use cases, not domain model. Entities, value
objects, policies and every other Domain namespace stay out of the Api; it gets data only as
Application DTOs.

Two architecture tests enforce it: the allow-list in `DependencyRuleTests` adds
`ReqMapper.Domain` to the Api, and a new rule fails if any Api type depends on a Domain type
outside `ReqMapper.Domain.Results`. The forbidden list is built from the Domain assembly by
reflection, so a new Domain namespace is forbidden without editing the test.

## Alternatives considered

- **Move the Result types to a new shared project** (for example `ReqMapper.SharedKernel`)
  that Domain, Application and Api reference: the Domain would then reference something, a new
  project and two new table rows appear for four small types, and a newcomer has one more
  project to understand. It changes the table more than this decision does.
- **Application defines its own result and error types and maps from the Domain's**: a second
  `Result` with the same shape (the duplication `no-shortcuts.md` forbids), a conversion in every
  handler that returns one, and two types with one name for readers to tell apart. It touches
  five handlers, `TeamMemberLookup`, the mapping, the endpoints and their tests to gain nothing a
  test cannot already guarantee.
- **Put the Result types in `ReqMapper.Agents.Abstractions`**, which every layer may see: a
  published library would carry this app's error contract, and the Domain still may not
  reference it.
- **Move `ToProblem()` into Application**: Application would depend on ASP.NET Core types,
  which breaks the layer rules more seriously.

## Consequences

- Positive: no production code changes; one `Result` type from the domain rule to the HTTP
  edge; the call `handler.HandleAsync(...)` → `result.Errors.ToProblem()` reads straight through.
- Positive: the namespace rule is stricter than before in one way: it names exactly what the
  Api may touch, instead of relying on the Api not happening to use other Domain types.
- Negative: the layer table has its first namespace-limited row, which a reader must notice.
  The rule file and `docs/architecture.md` say so next to the row.
- Later: if Application ever needs result data the Domain should not know (for example a
  paging token), it adds a DTO around the value, not a second `Result`.
- Enforcement: `tests/ReqMapper.ArchitectureTests/DependencyRuleTests.cs` (allow-list row and
  the `Api_uses_only_the_Result_types_of_the_Domain` rule); the Api row in
  `.claude/rules/architecture.md`; code review.
