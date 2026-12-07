# Endpoint example

`src/App/ReqMapper.Api/Endpoints/ResourcePool/ResourcePoolEndpoints.cs`, for `add-api-endpoint` §3.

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
