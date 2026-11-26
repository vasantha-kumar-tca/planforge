---
paths:
  - "**/*.cs"
  - "**/*.csproj"
  - "**/*.props"
---

# C# coding standard

Formatting and naming are enforced by `.editorconfig` and the analyzers (warnings fail the
build). This file covers what tools cannot check.

## Design (SOLID, applied concretely)

- **Single responsibility**: a class has one reason to change. If its name needs "And" or
  "Manager"/"Helper"/"Util", split it. Aim for classes under ~200 lines and methods under ~30.
- **Open/closed**: extend through new implementations of an interface (e.g. a new
  `ISkillMatchingStrategy`), not by adding `switch` branches on a type code.
- **Liskov**: subtypes honour the contract of the base; no `NotImplementedException` overrides.
- **Interface segregation**: small, role-based interfaces (`IResourceReader`, not
  `IResourceService` with 15 members). Interfaces live with their consumer (the port side).
- **Dependency inversion**: depend on abstractions injected through the constructor. No
  `new` of services, no service locator (`IServiceProvider.GetService` outside composition code),
  no static mutable state.
- Prefer **composition** over inheritance. Concrete classes are `sealed` unless designed for
  inheritance (an architecture test checks this).
- Use a design pattern when it removes a real problem, and name the class after the pattern so
  readers recognise it (`...Strategy`, `...Factory`, `...Adapter`, `...Policy`). Do not add
  patterns speculatively.

## Language usage

- File-scoped namespaces; namespace = folder path.
- One public type per file; file name = type name.
- Primary constructors for DI-only classes; assign to `private readonly` fields only when the
  parameter is captured in many members or needs validation.
- `record` / `record struct` for DTOs and value objects; classes for entities with identity.
- Immutable by default: `init` setters, `IReadOnlyList<T>`/`IReadOnlyCollection<T>` in public
  signatures. Never expose a mutable `List<T>` from an entity.
- Nullable reference types are on: model optionality honestly. The `!` operator is not allowed
  except in EF Core navigation initialisers where the framework guarantees it, with a comment.
- `async` all the way down; every async method takes and forwards a `CancellationToken`. No
  `.Result`, `.Wait()`, `async void` (except event handlers), or fire-and-forget tasks.
- Guard public entry points with `ArgumentNullException.ThrowIfNull` /
  `ArgumentOutOfRangeException.ThrowIfNegative` etc.
- No magic numbers or strings: use named constants, enums, or options.
- LINQ for querying; plain loops when they are clearer. Never LINQ with side effects.
- Logging through `ILogger<T>` with **source-generated** `[LoggerMessage]` methods (CA1848).
  Structured placeholders, never string interpolation in log messages.

## Error handling

- Catch only exceptions you can handle, as specifically as possible. No empty `catch`, no
  `catch (Exception)` except at the top-level boundary (global exception handler, agent tool
  boundary), where it must log and translate.
- Never use exceptions for expected control flow; return a `Result`.
- Do not swallow cancellation: let `OperationCanceledException` propagate.

## Public API and comments

- `src/Agents/**` is a published library: every public type and member has XML docs
  (the build enforces it). Keep its public surface minimal; prefer `internal`.
- In app code, comment **why**, not what. A comment explaining confusing code means the code
  should be renamed or extracted instead.
- No commented-out code, no `TODO` without an issue/ADR reference.

## Dependency injection

- Each project exposes one `Add<Layer>()` extension (`DependencyInjection.cs` /
  `ServiceCollectionExtensions.cs`); registrations for that project live there only.
- Lifetimes: stateless services `Singleton` or `Scoped`; `DbContext` and anything holding it
  `Scoped`. Never inject a scoped service into a singleton.
- Register explicitly. No assembly scanning: the composition root must be readable.
