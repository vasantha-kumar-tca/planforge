using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Infrastructure.Ai;
using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Agents.ExternalTools;

/// <summary>
/// Checks the <c>ExternalTools</c> section at startup (ADR 0015). Every message names the setting path and never
/// contains a key. The agent rules read the library's <see cref="AgentCatalog"/> and the <c>Llm</c> chains, so a
/// grant that could never work fails at startup instead of in a run.
/// </summary>
public sealed partial class ExternalToolsOptionsValidator(IOptions<LlmOptions> llm) : IValidateOptions<ExternalToolsOptions>
{
    /// <summary>The longest <c>ConnectTimeout</c> allowed: a longer wait would hold up every agent step.</summary>
    internal static readonly TimeSpan MaximumConnectTimeout = TimeSpan.FromMinutes(2);

    private const string Section = ExternalToolsOptions.SectionName;

    public ValidateOptionsResult Validate(string? name, ExternalToolsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];
        foreach ((string serverName, ExternalToolServerOptions server) in options.Servers)
        {
            string path = $"{Section}:{nameof(ExternalToolsOptions.Servers)}:{serverName}";
            ValidateName(path, "server name", serverName, failures);
            ValidateUrl(path, server, failures);
            ValidateApiKey(path, server, failures);
            ValidateConnectTimeout(path, server, failures);
            ValidateHosts(path, server, failures);
            ValidateAgents(path, server, failures);
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex ToolNamePattern();

    private static void ValidateName(string path, string what, string value, List<string> failures)
    {
        if (!ToolNamePattern().IsMatch(value))
        {
            failures.Add($"{path}: the {what} '{value}' must be 1 to 64 letters, digits, '_' or '-'.");
        }
    }

    private static void ValidateUrl(string path, ExternalToolServerOptions server, List<string> failures)
    {
        bool valid = Uri.TryCreate(server.Url, UriKind.Absolute, out Uri? url)
            && url.Scheme is "http" or "https";
        if (!valid)
        {
            failures.Add($"{path}:{nameof(ExternalToolServerOptions.Url)} must be an absolute http or https address; only Streamable HTTP servers are supported.");
        }
    }

    private static void ValidateApiKey(string path, ExternalToolServerOptions server, List<string> failures)
    {
        bool hasHeader = !string.IsNullOrWhiteSpace(server.ApiKeyHeader);
        bool hasKey = !string.IsNullOrWhiteSpace(server.ApiKey);
        if (hasHeader != hasKey)
        {
            failures.Add($"{path}: {nameof(ExternalToolServerOptions.ApiKeyHeader)} and {nameof(ExternalToolServerOptions.ApiKey)} must be set together or not at all.");
        }
    }

    private static void ValidateConnectTimeout(string path, ExternalToolServerOptions server, List<string> failures)
    {
        if (server.ConnectTimeout <= TimeSpan.Zero || server.ConnectTimeout > MaximumConnectTimeout)
        {
            failures.Add($"{path}:{nameof(ExternalToolServerOptions.ConnectTimeout)} ({server.ConnectTimeout:c}) must be more than zero and at most {MaximumConnectTimeout:c}.");
        }
    }

    private static void ValidateHosts(string path, ExternalToolServerOptions server, List<string> failures)
    {
        foreach (string host in server.AllowedUrlHosts)
        {
            bool bare = !string.IsNullOrWhiteSpace(host)
                && Uri.CheckHostName(host) is UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6;
            if (!bare)
            {
                failures.Add($"{path}:{nameof(ExternalToolServerOptions.AllowedUrlHosts)} entry '{host}' must be a bare host name, without scheme, path or port.");
            }
        }
    }

    private void ValidateAgents(string path, ExternalToolServerOptions server, List<string> failures)
    {
        foreach ((string agentName, List<string> tools) in server.Agents)
        {
            string agentPath = $"{path}:{nameof(ExternalToolServerOptions.Agents)}:{agentName}";
            AgentDescriptor? descriptor = AgentCatalog.All.FirstOrDefault(known => known.Name == agentName);
            if (descriptor is null)
            {
                failures.Add($"{agentPath}: '{agentName}' is not a known agent name.");
                continue;
            }

            if (!descriptor.AcceptsExternalTools)
            {
                failures.Add($"{agentPath}: the {agentName} agent does not accept external tools.");
            }
            else if (!HasToolCallingProfile(agentName))
            {
                failures.Add($"{agentPath}: the {agentName} agent needs a profile with ToolCalling true in its Llm chain to use external tools.");
            }

            foreach (string tool in tools)
            {
                ValidateName(agentPath, "tool name", tool, failures);
            }
        }
    }

    // The same chain the agent runs with: its own Llm:Agents entry, else Llm:Default.
    private bool HasToolCallingProfile(string agentName)
    {
        LlmOptions options = llm.Value;
        LlmRouteOptions? route = options.Agents.GetValueOrDefault(agentName) ?? options.Default;

        return route is not null
            && LlmUsage.ProfilesOf(route).Any(profile => options.Models.TryGetValue(profile, out LlmModelProfileOptions? model) && model.ToolCalling);
    }
}
