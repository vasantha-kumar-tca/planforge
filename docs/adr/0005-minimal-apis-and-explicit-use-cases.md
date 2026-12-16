# 0005. Minimal APIs with explicit use cases, no mediator

- **Status**: Superseded in part by [0038](0038-application-contracts-project-and-category-feature-layout.md)
- **Date**: 2026-11-26

## Context

The HTTP layer should be thin and easy to follow from route to business logic in a demo.

## Decision

- Endpoints are ASP.NET Core **minimal APIs**, one static `Map<Feature>Endpoints` extension per
  feature in `PlanForge.Api/Endpoints/<Feature>/`, registered explicitly in
  `EndpointRouteBuilderExtensions`. They use typed results so OpenAPI shows every response.
- Each use case is a class in `PlanForge.Application/<Feature>/<UseCase>/` with one public
  `HandleAsync` method, injected directly into the endpoint. **No mediator library.**
- Expected failures are returned as `Result`/`Result<T>` and mapped to RFC 7807
  ProblemDetails; exceptions are for unexpected failures and are handled globally.

## Alternatives considered

- **MVC controllers**: familiar, but more ceremony for the same result in .NET 10.
- **MediatR**: hides the call graph behind dispatch (harder to "go to definition" in a demo)
  and moved to a commercial licence.
- **Endpoint auto-discovery via reflection**: less wiring, but the composition is invisible.

## Consequences

- Positive: "go to definition" from route to logic works; few moving parts.
- Negative: cross-cutting behaviour (validation, logging) is explicit per use case or done with
  endpoint filters, not pipeline behaviours.
- Enforcement: `.claude/rules/architecture.md`, the `add-api-endpoint` skill, code review.
