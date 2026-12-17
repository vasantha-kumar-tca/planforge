using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.WhatIf;
using PlanForge.Agents.ExternalTools;

namespace PlanForge.Agents;

/// <summary>
/// Fails host startup, with a message that says what to do, when the options are out of range, name an
/// unknown agent, or a port the library cannot work without is not registered.
/// </summary>
internal sealed class PlanForgeAgentsOptionsValidator(IServiceProviderIsService registrations) : IValidateOptions<PlanForgeAgentsOptions>
{
    public ValidateOptionsResult Validate(string? name, PlanForgeAgentsOptions options)
    {
        List<string> failures = [];

        if (!registrations.IsService(typeof(ISkillNameNormaliser)))
        {
            failures.Add(
                $"AddPlanForgeAgents needs an {nameof(ISkillNameNormaliser)} registered by the host, so that the keys the host "
                + "stores and the keys the library derives from a model's answer agree. Register an implementation of "
                + $"{typeof(ISkillNameNormaliser).FullName}.");
        }

        if (options.MaxRepairAttempts < 0)
        {
            failures.Add($"{PlanForgeAgentsOptions.SectionName}:{nameof(options.MaxRepairAttempts)} must be zero or more.");
        }

        if (options.MaxSuggestionInputSkills < 2)
        {
            failures.Add($"{PlanForgeAgentsOptions.SectionName}:{nameof(options.MaxSuggestionInputSkills)} must be at least 2, because a group needs two skills.");
        }

        if (options.MaxWhatIfChanges is < 1 or > WhatIfParseLimits.MaxChanges)
        {
            failures.Add($"{PlanForgeAgentsOptions.SectionName}:{nameof(options.MaxWhatIfChanges)} must be between 1 and {WhatIfParseLimits.MaxChanges}.");
        }

        if (options.MapParallelism is < PlanForgeAgentsOptions.MinMapParallelism or > PlanForgeAgentsOptions.MaxMapParallelism)
        {
            failures.Add($"{PlanForgeAgentsOptions.SectionName}:{nameof(options.MapParallelism)} must be between {PlanForgeAgentsOptions.MinMapParallelism} and {PlanForgeAgentsOptions.MaxMapParallelism}.");
        }

        if (options.MapBatchSizePerWorker is < PlanForgeAgentsOptions.MinMapBatchSizePerWorker or > PlanForgeAgentsOptions.MaxMapBatchSizePerWorker)
        {
            failures.Add($"{PlanForgeAgentsOptions.SectionName}:{nameof(options.MapBatchSizePerWorker)} must be between {PlanForgeAgentsOptions.MinMapBatchSizePerWorker} and {PlanForgeAgentsOptions.MaxMapBatchSizePerWorker}.");
        }

        if (options.MinQuoteCharacters < 1)
        {
            failures.Add($"{PlanForgeAgentsOptions.SectionName}:{nameof(options.MinQuoteCharacters)} must be between 1 and {WhatIfParseLimits.MaxChanges}.");
        }

        if (options.MaxQuoteCharacters < options.MinQuoteCharacters)
        {
            failures.Add($"{PlanForgeAgentsOptions.SectionName}:{nameof(options.MaxQuoteCharacters)} must not be less than {nameof(options.MinQuoteCharacters)}.");
        }

        if (options.StreamedTextInterval < TimeSpan.Zero)
        {
            failures.Add($"{PlanForgeAgentsOptions.SectionName}:{nameof(options.StreamedTextInterval)} must not be negative.");
        }

        if (options.IntakeCheck.MaxSampleCharacters is < IntakeCheckOptions.MinSampleCharacters or > IntakeCheckOptions.MaxAllowedSampleCharacters)
        {
            failures.Add($"{PlanForgeAgentsOptions.SectionName}:{nameof(options.IntakeCheck)}:{nameof(options.IntakeCheck.MaxSampleCharacters)} must be between {IntakeCheckOptions.MinSampleCharacters} and {IntakeCheckOptions.MaxAllowedSampleCharacters}.");
        }

        if (options.SwapSuggester.MaxPoolSkillNames is < SwapSuggesterOptions.MinPoolSkillNames or > SwapSuggesterOptions.MaxAllowedPoolSkillNames)
        {
            failures.Add($"{PlanForgeAgentsOptions.SectionName}:{nameof(options.SwapSuggester)}:{nameof(options.SwapSuggester.MaxPoolSkillNames)} must be between {SwapSuggesterOptions.MinPoolSkillNames} and {SwapSuggesterOptions.MaxAllowedPoolSkillNames}.");
        }

        if (options.BlueprintAdvisor.MaxPoolSkillNames is < BlueprintAdvisorOptions.MinPoolSkillNames or > BlueprintAdvisorOptions.MaxAllowedPoolSkillNames)
        {
            failures.Add($"{PlanForgeAgentsOptions.SectionName}:{nameof(options.BlueprintAdvisor)}:{nameof(options.BlueprintAdvisor.MaxPoolSkillNames)} must be between {BlueprintAdvisorOptions.MinPoolSkillNames} and {BlueprintAdvisorOptions.MaxAllowedPoolSkillNames}.");
        }

        if (options.BlueprintAdvisor.MaxEvidenceQuotesPerChoice is < 0 or > BlueprintAdvisorOptions.MaxAllowedEvidenceQuotesPerChoice)
        {
            failures.Add($"{PlanForgeAgentsOptions.SectionName}:{nameof(options.BlueprintAdvisor)}:{nameof(options.BlueprintAdvisor.MaxEvidenceQuotesPerChoice)} must be between 0 and {BlueprintAdvisorOptions.MaxAllowedEvidenceQuotesPerChoice}.");
        }

        ValidateExternalTools(options.ExternalTools, failures);

        foreach (string agentName in options.PromptOverrides.Keys.Where(key => AgentCatalog.All.All(agent => agent.Name != key)))
        {
            failures.Add($"{PlanForgeAgentsOptions.SectionName}:{nameof(options.PromptOverrides)} names an unknown agent '{agentName}'.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void ValidateExternalTools(ExternalToolLimitsOptions limits, List<string> failures)
    {
        string section = $"{PlanForgeAgentsOptions.SectionName}:{nameof(PlanForgeAgentsOptions.ExternalTools)}";

        if (limits.CallTimeout <= TimeSpan.Zero || limits.CallTimeout > ExternalToolLimitsOptions.MaxCallTimeout)
        {
            failures.Add($"{section}:{nameof(limits.CallTimeout)} must be more than zero and at most {ExternalToolLimitsOptions.MaxCallTimeout}.");
        }

        if (limits.MaxCallsPerStep < 1)
        {
            failures.Add($"{section}:{nameof(limits.MaxCallsPerStep)} must be at least 1.");
        }

        if (limits.CallsPerExpectedChoice is < 0 or > ExternalToolLimitsOptions.MaxCallsPerExpectedChoice)
        {
            failures.Add($"{section}:{nameof(limits.CallsPerExpectedChoice)} must be between 0 and {ExternalToolLimitsOptions.MaxCallsPerExpectedChoice}.");
        }

        if (limits.MaxCallsPerStepCeiling < limits.MaxCallsPerStep || limits.MaxCallsPerStepCeiling > ExternalToolLimitsOptions.MaxAllowedCallsPerStepCeiling)
        {
            failures.Add($"{section}:{nameof(limits.MaxCallsPerStepCeiling)} must be between {nameof(limits.MaxCallsPerStep)} and {ExternalToolLimitsOptions.MaxAllowedCallsPerStepCeiling}.");
        }

        if (limits.MaxReferencesPerChoice is < 1 or > ExternalToolLimitsOptions.MaxAllowedReferences)
        {
            failures.Add($"{section}:{nameof(limits.MaxReferencesPerChoice)} must be between 1 and {ExternalToolLimitsOptions.MaxAllowedReferences}.");
        }

        if (limits.MaxReferencesPerNarrative is < 1 or > ExternalToolLimitsOptions.MaxAllowedReferences)
        {
            failures.Add($"{section}:{nameof(limits.MaxReferencesPerNarrative)} must be between 1 and {ExternalToolLimitsOptions.MaxAllowedReferences}.");
        }

        if (limits.MaxArgumentCharacters < 1)
        {
            failures.Add($"{section}:{nameof(limits.MaxArgumentCharacters)} must be at least 1.");
        }

        if (limits.MaxResultCharacters < 1)
        {
            failures.Add($"{section}:{nameof(limits.MaxResultCharacters)} must be at least 1.");
        }

        if (limits.MaxDisplayTargetLength < 2)
        {
            failures.Add($"{section}:{nameof(limits.MaxDisplayTargetLength)} must be at least 2.");
        }
    }
}
