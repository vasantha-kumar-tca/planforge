using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Application.Helpers.Planning;

/// <summary>
/// Tells a delivery or operations choice (testing, CI/CD, hosting, monitoring, source control, build) from a runtime part
/// of the solution. The diagram draws only runtime parts as containers; delivery choices stay selectable boxes outside the
/// boundary, with no arrows. The rule: a choice of kind <see cref="ContainerKind.Other"/> is delivery, and so is a
/// <see cref="ContainerKind.Service"/> or <see cref="ContainerKind.Api"/> whose layer name contains a tooling word. Web and
/// mobile apps, stores, queues, caches and identity providers are always runtime. Pure: the same choice gives the same answer.
/// </summary>
internal static class DeliveryLayerClassifier
{
    private static readonly string[] _toolingWords =
    [
        "test", "ci/cd", "cicd", "pipeline", "hosting", "deploy", "monitor", "observab", "logging",
        "source control", "version control", "build", "devops", "infrastructure",
    ];

    /// <summary>True when the choice is tooling or delivery rather than a runtime part.</summary>
    public static bool IsDelivery(TechChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);

        return choice.Kind switch
        {
            ContainerKind.Other => true,
            ContainerKind.Service or ContainerKind.Api => _toolingWords.Any(word => choice.Layer.Contains(word, StringComparison.OrdinalIgnoreCase)),
            _ => false,
        };
    }
}
