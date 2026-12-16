using PlanForge.Application.Models.Planning;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Planning;

/// <summary>Checks the shape of a decision. Whether the layers exist in the blueprint is the handler's check, because it needs the blueprint.</summary>
internal static class DecideBlueprintValidator
{
    public static IReadOnlyList<ResultError> Validate(DecideBlueprintCommand command)
    {
        List<ResultError> errors = [];
        HashSet<string> layers = new(StringComparer.OrdinalIgnoreCase);

        for (int index = 0; index < command.Swaps.Count; index++)
        {
            BlueprintSwapInput swap = command.Swaps[index];

            // One swap per layer: a second one for the same layer would be ambiguous.
            if (string.IsNullOrWhiteSpace(swap.Layer) || !layers.Add(swap.Layer.Trim()))
            {
                errors.Add(PlanningRunErrors.SwapLayerInvalid(index));
            }

            if (!IsValidText(swap.Technology))
            {
                errors.Add(PlanningRunErrors.SwapTechnologyInvalid(index));
            }

            if (!IsValidText(swap.SkillName))
            {
                errors.Add(PlanningRunErrors.SwapSkillNameInvalid(index));
            }
        }

        return errors;
    }

    private static bool IsValidText(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.Trim().Length <= PlanningRunLimits.MaxSwapTextLength;
}
