using System.Text.RegularExpressions;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Application.Helpers.Planning;

/// <summary>
/// Puts a delivery (tooling) choice into one <see cref="DeliveryGroup"/> by keywords in its layer name. A keyword must
/// start a word, so "Security" matches <c>secur</c> but "Resource" does not match <c>source</c> and "Rebuild" does not
/// match <c>build</c>. The rules are tried in a fixed order and the first match wins, so "Dependency updates" is
/// Security even though it could be build tooling. Pure: the same layer gives the same group, and the model never picks it.
/// </summary>
internal static class DeliveryGroupClassifier
{
    private static readonly (DeliveryGroup Group, Regex Pattern)[] _rules =
    [
        RuleOf(DeliveryGroup.Security, "secur", "secret", "vault", "dependency update", "scan"),
        RuleOf(DeliveryGroup.Testing, "test", "quality"),
        RuleOf(DeliveryGroup.SourceAndCiCd, "source", "version control", "ci/cd", "cicd", "pipeline", "infrastructure as code", "build", "release"),
        RuleOf(DeliveryGroup.HostingAndOps, "hosting", "deploy", "registry", "monitor", "observab", "logging", "feature flag", "configuration"),
    ];

    /// <summary>The group of a choice.</summary>
    public static DeliveryGroup GroupOf(TechChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);

        foreach ((DeliveryGroup group, Regex pattern) in _rules)
        {
            if (pattern.IsMatch(choice.Layer))
            {
                return group;
            }
        }

        return DeliveryGroup.OtherTooling;
    }

    private static (DeliveryGroup Group, Regex Pattern) RuleOf(DeliveryGroup group, params string[] words)
    {
        string alternatives = string.Join('|', words.Select(Regex.Escape));
        return (group, new Regex($@"\b(?:{alternatives})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)));
    }
}
