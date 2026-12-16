using Microsoft.Extensions.Options;
using PlanForge.Agents.Abstractions;

namespace PlanForge.Infrastructure.Ai.Options;

/// <summary>
/// Checks the <c>Llm</c> section at startup (ADR 0030). Every message names the setting path and never contains a
/// key. The shape rules apply as soon as anything but the checked-in <c>Resilience</c> and <c>StartupProbe</c> is
/// present; the key rule applies once any endpoint has a key (a missing key everywhere means "not configured").
/// </summary>
public sealed class LlmOptionsValidator : IValidateOptions<LlmOptions>
{
    private const string Section = LlmOptions.SectionName;
    private const string EndpointsPath = $"{Section}:{nameof(LlmOptions.Endpoints)}";
    private const string ModelsPath = $"{Section}:{nameof(LlmOptions.Models)}";
    private const string DefaultPath = $"{Section}:{nameof(LlmOptions.Default)}";
    private const string AgentsPath = $"{Section}:{nameof(LlmOptions.Agents)}";
    private const string ResiliencePath = $"{Section}:{nameof(LlmOptions.Resilience)}";
    private const string StartupProbePath = $"{Section}:{nameof(LlmOptions.StartupProbe)}";

    public ValidateOptionsResult Validate(string? name, LlmOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        ValidateResilience(options.Resilience, failures);
        ValidateStartupProbe(options.StartupProbe, failures);

        if (options.HasShape)
        {
            ValidateDefaultExists(options, failures);
            ValidateEndpoints(options, failures);
            ValidateProfiles(options, failures);
            ValidateRoutes(options, failures);
            ValidateAgentNames(options, failures);
            ValidateToolCallingChains(options, failures);
        }

        if (options.IsConfigured)
        {
            ValidateKeysOfUsedEndpoints(options, failures);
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

    private static void ValidateDefaultExists(LlmOptions options, List<string> failures)
    {
        if (options.Default is not null)
        {
            return;
        }

        string present = options.Endpoints.Count > 0 ? EndpointsPath : options.Models.Count > 0 ? ModelsPath : AgentsPath;
        failures.Add($"{DefaultPath} is required when {present} has entries.");
    }

    private static void ValidateEndpoints(LlmOptions options, List<string> failures)
    {
        foreach ((string endpointName, LlmEndpointOptions endpoint) in options.Endpoints)
        {
            string path = $"{EndpointsPath}:{endpointName}:{nameof(LlmEndpointOptions.BaseUrl)}";

            if (endpoint.BaseUrl is null)
            {
                failures.Add($"{path} is required.");
            }
            else if (!IsAbsoluteHttpUrl(endpoint.BaseUrl))
            {
                failures.Add($"{path} must be an absolute http or https URL.");
            }
        }
    }

    private static bool IsAbsoluteHttpUrl(Uri url) =>
        url.IsAbsoluteUri && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps);

    private static void ValidateProfiles(LlmOptions options, List<string> failures)
    {
        foreach ((string profileName, LlmModelProfileOptions profile) in options.Models)
        {
            string path = $"{ModelsPath}:{profileName}";
            string endpointPath = $"{path}:{nameof(LlmModelProfileOptions.Endpoint)}";

            if (string.IsNullOrWhiteSpace(profile.Endpoint))
            {
                failures.Add($"{endpointPath} is required.");
            }
            else if (!options.Endpoints.ContainsKey(profile.Endpoint))
            {
                failures.Add($"{endpointPath} names '{profile.Endpoint}', which is not in {EndpointsPath} (known: {Known(options.Endpoints.Keys)}).");
            }

            if (string.IsNullOrWhiteSpace(profile.ModelId))
            {
                failures.Add($"{path}:{nameof(LlmModelProfileOptions.ModelId)} is required: it is the model name the endpoint knows.");
            }
        }
    }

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
        ValidateProfileName($"{path}:{nameof(LlmRouteOptions.Model)}", route.Model, options, failures);

        for (int position = 0; position < route.Fallbacks.Count; position++)
        {
            ValidateProfileName($"{path}:{nameof(LlmRouteOptions.Fallbacks)}:{position}", route.Fallbacks[position], options, failures);
        }
    }

    private static void ValidateProfileName(string path, string? profileName, LlmOptions options, List<string> failures)
    {
        if (string.IsNullOrWhiteSpace(profileName))
        {
            failures.Add($"{path} is required: name a profile of {ModelsPath} (known: {Known(options.Models.Keys)}).");
        }
        else if (!options.Models.ContainsKey(profileName))
        {
            failures.Add($"{path} names '{profileName}', which is not in {ModelsPath} (known: {Known(options.Models.Keys)}).");
        }
    }

    private static string Known(IEnumerable<string> names)
    {
        string[] sorted = [.. names.Order(StringComparer.OrdinalIgnoreCase)];

        return sorted.Length == 0 ? "none" : string.Join(", ", sorted);
    }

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
        bool hasToolCallingProfile = LlmUsage.ProfilesOf(route).Any(profileName =>
            options.Models.TryGetValue(profileName, out LlmModelProfileOptions? profile) && profile.ToolCalling);

        if (!hasToolCallingProfile)
        {
            failures.Add(
                $"{path} has no profile with {nameof(LlmModelProfileOptions.ToolCalling)}: true in its chain, but {reason}. " +
                $"Add such a profile to the chain, or set {nameof(LlmModelProfileOptions.ToolCalling)}: true on a profile whose model supports it.");
        }
    }

    private static void ValidateKeysOfUsedEndpoints(LlmOptions options, List<string> failures)
    {
        foreach (string endpointName in LlmUsage.UsedEndpoints(options))
        {
            if (string.IsNullOrWhiteSpace(options.Endpoints[endpointName].ApiKey))
            {
                failures.Add($"{LlmKeyHint.KeyPath(endpointName)} is required, because a profile in a chain uses endpoint '{endpointName}'. {LlmKeyHint.HowToSet(endpointName)}");
            }
        }
    }
}
