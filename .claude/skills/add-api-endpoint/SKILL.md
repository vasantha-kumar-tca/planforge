---
name: add-api-endpoint
description: Use when adding a minimal API endpoint end to end (use case, DTOs, persistence if needed, ProblemDetails mapping, tests).
---

# Add an API endpoint

Example used below: `GET /api/resources/{id}` in feature `ResourcePool`. Replace names.

This skill covers the endpoint end to end. If the use case or persistence is substantial, follow
your `add-use-case` and `add-persistence` skills for those parts; steps 1–2 below are the short
version.

## 1. Application: the use case

`src/App/PlanForge.Application/` (ADR 0038): handler and validator in `Services/ResourcePool/`, query,
response and mappings in `Models/ResourcePool/`.

- `GetResourceQuery.cs`: `public sealed record GetResourceQuery(Guid ResourceId);`
- `ResourceResponse.cs`: response record with only what the client needs (never a Domain entity).
- `GetResourceHandler.cs`: `public sealed class GetResourceHandler(IResourceRepository repository)`
  with `Task<Result<ResourceResponse>> HandleAsync(GetResourceQuery query, CancellationToken ct)`.
  Expected failures (`not found`, `validation`) return `Result` errors, not exceptions.
- Validation for commands: a validator class next to the command, called first in the handler.
- Port: if new data access is needed, add/extend an interface in
  `PlanForge.Application.Contracts/Repositories/ResourcePool/` (e.g. `IResourceRepository`), with only the members this use case needs.
- Register the handler in `Application/DependencyInjection.cs`.

## 2. Infrastructure (only if a port changed)

- Implement the port in `src/App/PlanForge.Infrastructure/Persistence/Repositories/`.
- Use `AsNoTracking()` for reads; project to what you need; pass the `CancellationToken`.
- New entity or column: Fluent API configuration in `Persistence/Configurations/`, then
  `dotnet tool restore`, then
  `dotnet ef migrations add <PascalCaseName> --project src/App/PlanForge.Infrastructure --startup-project src/App/PlanForge.Api --output-dir Persistence/Migrations`.
- Register in `Infrastructure/DependencyInjection.cs`.

## 3. Api: the endpoint

`src/App/PlanForge.Api/Endpoints/ResourcePool/ResourcePoolEndpoints.cs`

One `internal static class <Feature>Endpoints` with `Map<Feature>Endpoints(this IEndpointRouteBuilder)`:
a `MapGroup("/api/...")` with tags, one named route per handler method, each returning
`result.ToProblem()`. Example: [reference/endpoint-example.md](reference/endpoint-example.md).


- Typed results (`Results<...>`) so OpenAPI shows every status code.
- No logic beyond binding, calling the handler, and mapping the result.
- Add `app.MapResourcePoolEndpoints();` in `EndpointRouteBuilderExtensions.MapApiEndpoints`
  if the feature group is new.

## 4. Tests

- `tests/PlanForge.Application.Tests/Services/ResourcePool/GetResourceHandlerTests.cs`: success, not
  found, and each validation rule; repository substituted with NSubstitute.
- `tests/PlanForge.Api.IntegrationTests/ResourcePool/...EndpointTests.cs`: status codes and
  JSON shape via `WebApplicationFactory<Program>`, including the ProblemDetails body on failure.
- Create a test project if it does not exist yet (same csproj shape as the existing test
  projects; add it to `PlanForge.slnx`).

## 5. Verify

`dotnet build PlanForge.slnx` and `dotnet test --solution PlanForge.slnx` green, zero warnings.
