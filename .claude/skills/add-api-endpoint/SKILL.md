---
name: add-api-endpoint
description: Step-by-step recipe for adding a ReqMapper HTTP endpoint end to end through Clean Architecture - Application use case with request/response DTOs and validation, Infrastructure persistence if needed, a minimal API endpoint in the feature's endpoint group, ProblemDetails error mapping, and unit plus integration tests. Use whenever a backend feature needs a new or changed endpoint.
context: fork
agent: backend-dev
---

# Add an API endpoint

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Example used below: `GET /api/resources/{id}` in feature `ResourcePool`. Replace names.

This skill covers the endpoint end to end. If the use case or persistence is substantial, follow
your `add-use-case` and `add-persistence` skills for those parts; steps 1–2 below are the short
version.

## 1. Application: the use case

`src/App/ReqMapper.Application/ResourcePool/GetResource/`

- `GetResourceQuery.cs`: `public sealed record GetResourceQuery(Guid ResourceId);`
- `ResourceResponse.cs`: response record with only what the client needs (never a Domain entity).
- `GetResourceHandler.cs`: `public sealed class GetResourceHandler(IResourceRepository repository)`
  with `Task<Result<ResourceResponse>> HandleAsync(GetResourceQuery query, CancellationToken ct)`.
  Expected failures (`not found`, `validation`) return `Result` errors, not exceptions.
- Validation for commands: a validator class next to the command, called first in the handler.
- Port: if new data access is needed, add/extend an interface in `Application/ResourcePool/`
  (e.g. `IResourceRepository`), with only the members this use case needs.
- Register the handler in `Application/DependencyInjection.cs`.

## 2. Infrastructure (only if a port changed)

- Implement the port in `src/App/ReqMapper.Infrastructure/Persistence/Repositories/`.
- Use `AsNoTracking()` for reads; project to what you need; pass the `CancellationToken`.
- New entity or column: Fluent API configuration in `Persistence/Configurations/`, then
  `dotnet tool restore`, then
  `dotnet ef migrations add <PascalCaseName> --project src/App/ReqMapper.Infrastructure --startup-project src/App/ReqMapper.Api --output-dir Persistence/Migrations`.
- Register in `Infrastructure/DependencyInjection.cs`.

## 3. Api: the endpoint

`src/App/ReqMapper.Api/Endpoints/ResourcePool/ResourcePoolEndpoints.cs`

```csharp
internal static class ResourcePoolEndpoints
{
    public static IEndpointRouteBuilder MapResourcePoolEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/resources").WithTags("Resource pool");

        group.MapGet("/{id:guid}", GetResourceAsync).WithName("GetResource");

        return app;
    }

    private static async Task<Results<Ok<ResourceResponse>, ProblemHttpResult>> GetResourceAsync(
        Guid id, GetResourceHandler handler, CancellationToken cancellationToken)
    {
        Result<ResourceResponse> result = await handler.HandleAsync(new GetResourceQuery(id), cancellationToken);
        return result.ToProblem();   // Http/ResultHttpMapping: ErrorType -> status, ProblemDetails
    }
}
```

- Typed results (`Results<...>`) so OpenAPI shows every status code.
- No logic beyond binding, calling the handler, and mapping the result.
- Add `app.MapResourcePoolEndpoints();` in `EndpointRouteBuilderExtensions.MapApiEndpoints`
  if the feature group is new.

## 4. Tests

- `tests/ReqMapper.Application.Tests/ResourcePool/GetResourceHandlerTests.cs`: success, not
  found, and each validation rule; repository substituted with NSubstitute.
- `tests/ReqMapper.Api.IntegrationTests/ResourcePool/...EndpointTests.cs`: status codes and
  JSON shape via `WebApplicationFactory<Program>`, including the ProblemDetails body on failure.
- Create a test project if it does not exist yet (same csproj shape as the existing test
  projects; add it to `ReqMapper.slnx`).

## 5. Verify

`dotnet build ReqMapper.slnx` and `dotnet test --solution ReqMapper.slnx` green, zero warnings.
