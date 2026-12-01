using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Ai;

/// <summary>
/// Which profiles and endpoints the configured chains use (ADR 0030). One definition of "used", shared by the
/// validator (every used endpoint needs a key), the probe (one request per used profile) and the probe cache.
/// Names that do not resolve are skipped: the validator reports them.
/// </summary>
internal static class LlmUsage
{
    /// <summary>The profile names of a route: the primary, then the fallbacks. Blank entries are skipped.</summary>
    public static IEnumerable<string> ProfilesOf(LlmRouteOptions route) =>
        new[] { route.Model }.Concat(route.Fallbacks).OfType<string>().Where(name => !string.IsNullOrWhiteSpace(name));

    /// <summary>The distinct profiles of the <c>Default</c> and <c>Agents</c> chains that exist, in first-use order.</summary>
    public static IReadOnlyList<string> UsedProfiles(LlmOptions options)
    {
        IEnumerable<LlmRouteOptions> routes = options.Default is null ? options.Agents.Values : options.Agents.Values.Prepend(options.Default);

        return
        [
            .. routes
                .SelectMany(ProfilesOf)
                .Where(options.Models.ContainsKey)
                .Select(name => options.Models.Keys.First(known => string.Equals(known, name, StringComparison.OrdinalIgnoreCase)))
                .Distinct(StringComparer.OrdinalIgnoreCase),
        ];
    }

    /// <summary>The distinct endpoints that the used profiles name and that exist, in first-use order.</summary>
    public static IReadOnlyList<string> UsedEndpoints(LlmOptions options) =>
    [
        .. UsedProfiles(options)
            .Select(profile => options.Models[profile].Endpoint)
            .OfType<string>()
            .Where(options.Endpoints.ContainsKey)
            .Select(name => options.Endpoints.Keys.First(known => string.Equals(known, name, StringComparison.OrdinalIgnoreCase)))
            .Distinct(StringComparer.OrdinalIgnoreCase),
    ];
}
