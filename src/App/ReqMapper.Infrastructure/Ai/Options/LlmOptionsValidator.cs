using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions;

namespace ReqMapper.Infrastructure.Ai.Options;

/// <summary>
/// Checks the <c>Llm</c> section at startup (ADR 0010, ADR 0017). Every message names the setting path
/// and never contains a key. An empty configuration is valid (not configured); anything present is checked in full.
/// </summary>
public sealed class LlmOptionsValidator : IValidateOptions<LlmOptions>
{
    private const string Section = LlmOptions.SectionName;
    private const string EndpointsPath = $"{Section}:{nameof(LlmOptions.Endpoints)}";
    private const string DefaultPath = $"{Section}:{nameof(LlmOptions.Default)}";
    private const string AgentsPath = $"{Section}:{nameof(LlmOptions.Agents)}";
    private const string ResiliencePath = $"{Section}:{nameof(LlmOptions.Resilience)}";
    private const string StartupProbePath = $"{Section}:{nameof(LlmOptions.StartupProbe)}";
    private const string ApiProjectPath = "src/App/ReqMapper.Api";

    public ValidateOptionsResult Validate(string? name, LlmOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        ValidateResilience(options.Resilience, failures);
        ValidateStartupProbe(options.StartupProbe, failures);

        if (options.IsConfigured)
        {
            ValidateCompleteness(options, failures);
            ValidateEndpoints(options, failures);
            ValidateRoutes(options, failures);
            ValidateAgentNames(options, failures);
            ValidateToolCallingChains(options, failures);
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void ValidateResilience(LlmResilienceOptions resilience, List<string> failures)
    {
        int retries = resilience.MaxRetriesPerEndpoint;
        if (retries is < LlmResilienceOptions.MinimumRetriesPerEndpoint or > LlmResilienceOptions.MaximumRetriesPerEndpoint)
        {
            failures.Add(
                $"{ResiliencePath}:{nameof(LlmResilienceOptions.MaxRetriesPerEndpoint)} ({retries}) must be from " +
                $"{LlmResilienceOptions.MinimumRetriesPerEndpoint} to {LlmResilienceOptions.MaximumRetriesPerEndpoint}.");
        }

        AddTimeoutFailure(
            $"{ResiliencePath}:{nameof(LlmResilienceOptions.AttemptTimeout)}",
            resilience.AttemptTimeout,
            LlmResilienceOptions.MaximumAttemptTimeout,
            failures);
    }

    private static void ValidateStartupProbe(LlmStartupProbeOptions probe, List<string> failures) =>
        AddTimeoutFailure(
            $"{StartupProbePath}:{nameof(LlmStartupProbeOptions.Timeout)}",
            probe.Timeout,
            LlmStartupProbeOptions.MaximumTimeout,
            failures);

    private static void AddTimeoutFailure(string path, TimeSpan value, TimeSpan maximum, List<string> failures)
    {
        if (value <= TimeSpan.Zero || value > maximum)
        {
            failures.Add($"{path} ({value:c}) must be more than zero and at most {maximum:c}.");
        }
    }

    private static void ValidateCompleteness(LlmOptions options, List<string> failures)
    {
        if (options.Default is null)
        {
            string present = options.Endpoints.Count > 0 ? EndpointsPath : AgentsPath;
            failures.Add($"{DefaultPath} is required when {present} has entries.");
        }

        if (options.Endpoints.Count == 0)
        {
            string present = options.Default is not null ? DefaultPath : AgentsPath;
            failures.Add($"{EndpointsPath} is required when {present} is set: every route names an endpoint.");
        }
    }

    private static void ValidateEndpoints(LlmOptions options, List<string> failures)
    {
        foreach ((string endpointName, LlmEndpointOptions endpoint) in options.Endpoints)
        {
            string path = $"{EndpointsPath}:{endpointName}";

            if (endpoint.BaseUrl is null)
            {
                failures.Add($"{path}:{nameof(LlmEndpointOptions.BaseUrl)} is required.");
            }
            else if (!IsAbsoluteHttpUrl(endpoint.BaseUrl))
            {
                failures.Add($"{path}:{nameof(LlmEndpointOptions.BaseUrl)} must be an absolute http or https URL.");
            }

            if (string.IsNullOrWhiteSpace(endpoint.ApiKey))
            {
                string keyPath = $"{path}:{nameof(LlmEndpointOptions.ApiKey)}";
                failures.Add(
                    $"{keyPath} is required. Set it with dotnet user-secrets set \"{keyPath}\" \"<key>\" --project {ApiProjectPath}, " +
                    $"or the {keyPath.Replace(":", "__", StringComparison.Ordinal)} environment variable.");
            }

            if (string.IsNullOrWhiteSpace(endpoint.Model))
            {
                failures.Add($"{path}:{nameof(LlmEndpointOptions.Model)} is required: it is the model of every route that names none.");
            }
        }
    }

    private static bool IsAbsoluteHttpUrl(Uri url) =>
        url.IsAbsoluteUri && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps);

    private static void ValidateRoutes(LlmOptions options, List<string> failures)
    {
        if (options.Default is not null)
        {
            ValidateRoute(DefaultPath, options.Default, options, failures);
        }

        foreach ((string agentName, LlmRouteOptions route) in options.Agents)
        {
            ValidateRoute($"{AgentsPath}:{agentName}", route, options, failures);
        }
    }

    private static void ValidateRoute(string path, LlmRouteOptions route, LlmOptions options, List<string> failures)
    {
        ValidateChainEntry(path, route.Endpoint, route.Model, options, failures);

        for (int position = 0; position < route.Fallbacks.Count; position++)
        {
            LlmFallbackOptions fallback = route.Fallbacks[position];
            ValidateChainEntry($"{path}:{nameof(LlmRouteOptions.Fallbacks)}:{position}", fallback.Endpoint, fallback.Model, options, failures);
        }
    }

    private static void ValidateChainEntry(string path, string? endpointName, string? model, LlmOptions options, List<string> failures)
    {
        string endpointPath = $"{path}:{nameof(LlmRouteOptions.Endpoint)}";

        if (string.IsNullOrWhiteSpace(endpointName))
        {
            failures.Add($"{endpointPath} is required.");
        }
        else if (!options.Endpoints.ContainsKey(endpointName))
        {
            failures.Add($"{endpointPath} names '{endpointName}', which is not in {EndpointsPath} (known: {KnownEndpoints(options)}).");
        }

        // An absent Model means "the endpoint's Model"; a blank one is a typo, not a choice.
        if (model is not null && string.IsNullOrWhiteSpace(model))
        {
            failures.Add($"{path}:{nameof(LlmRouteOptions.Model)} is blank. Remove it to use the endpoint's Model, or name a model.");
        }
    }

    private static string KnownEndpoints(LlmOptions options) =>
        options.Endpoints.Count == 0 ? "none" : string.Join(", ", options.Endpoints.Keys.Order(StringComparer.OrdinalIgnoreCase));

    private static void ValidateAgentNames(LlmOptions options, List<string> failures)
    {
        foreach (string agentName in options.Agents.Keys)
        {
            if (!AgentCatalog.All.Any(agent => agent.Name == agentName))
            {
                string known = string.Join(", ", AgentCatalog.All.Select(agent => agent.Name));
                failures.Add($"{AgentsPath}:{agentName} is not a known agent (known: {known}).");
            }
        }
    }

    private static void ValidateToolCallingChains(LlmOptions options, List<string> failures)
    {
        foreach (AgentDescriptor agent in AgentCatalog.All.Where(agent => agent.RequiresToolCalling))
        {
            if (options.Agents.TryGetValue(agent.Name, out LlmRouteOptions? route))
            {
                AddToolCallingFailure($"{AgentsPath}:{agent.Name}", route, options, $"{agent.Name} calls tools", failures);
            }
            else if (options.Default is not null)
            {
                AddToolCallingFailure(
                    DefaultPath,
                    options.Default,
                    options,
                    $"{agent.Name} calls tools and has no {AgentsPath} entry, so it uses this chain",
                    failures);
            }
        }
    }

    private static void AddToolCallingFailure(string path, LlmRouteOptions route, LlmOptions options, string reason, List<string> failures)
    {
        IEnumerable<string?> chain = [route.Endpoint, .. route.Fallbacks.Select(fallback => fallback.Endpoint)];
        bool hasToolCallingEndpoint = chain.Any(endpointName =>
            endpointName is not null
            && options.Endpoints.TryGetValue(endpointName, out LlmEndpointOptions? endpoint)
            && endpoint.ToolCalling);

        if (!hasToolCallingEndpoint)
        {
            failures.Add(
                $"{path} has no endpoint with {nameof(LlmEndpointOptions.ToolCalling)}: true in its chain, but {reason}. " +
                $"Add such an endpoint to the chain, or set {nameof(LlmEndpointOptions.ToolCalling)}: true on an endpoint that supports it.");
        }
    }
}
