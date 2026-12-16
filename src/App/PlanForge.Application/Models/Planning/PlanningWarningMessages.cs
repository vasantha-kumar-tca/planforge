using PlanForge.Domain.Planning;

namespace PlanForge.Application.Models.Planning;

/// <summary>The sentence the user reads for each warning a run recorded; the wording lives here, not in the domain or the client.</summary>
internal static class PlanningWarningMessages
{
    public static string For(PlanningRunWarning warning) => (warning.Code, warning.Stage) switch
    {
        (PlanningWarningCode.ExternalToolsUnavailable, PlanningRunStage.DesigningBlueprint) =>
            "External documentation was unavailable while designing the blueprint. The blueprint was made without it.",
        (PlanningWarningCode.ExternalToolsUnavailable, PlanningRunStage.ReviewingRisks) =>
            "External documentation was unavailable while reviewing risks. The risk notes were written without it.",
        (PlanningWarningCode.ExternalToolsUnavailable, _) =>
            "External documentation was unavailable during this step. It ran without it.",
        (PlanningWarningCode.IntakeCheckInconclusive, _) =>
            "The scope check was inconclusive; planning continued.",
        _ => throw new ArgumentOutOfRangeException(nameof(warning), warning, "Unknown planning warning."),
    };
}
