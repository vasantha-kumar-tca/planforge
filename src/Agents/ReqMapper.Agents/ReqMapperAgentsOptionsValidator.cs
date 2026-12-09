using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.WhatIf;
using ReqMapper.Agents.ExternalTools;

namespace ReqMapper.Agents;

/// <summary>
/// Fails host startup, with a message that says what to do, when the options are out of range, name an
/// unknown agent, or a port the library cannot work without is not registered.
/// </summary>
internal sealed class ReqMapperAgentsOptionsValidator(IServiceProviderIsService registrations) : IValidateOptions<ReqMapperAgentsOptions>
{
    public ValidateOptionsResult Validate(string? name, ReqMapperAgentsOptions options)
    {
        List<string> failures = [];

        if (!registrations.IsService(typeof(ISkillNameNormaliser)))
        {
            failures.Add(
                $"AddReqMapperAgents needs an {nameof(ISkillNameNormaliser)} registered by the host, so that the keys the host "
                + "stores and the keys the library derives from a model's answer agree. Register an implementation of "
                + $"{typeof(ISkillNameNormaliser).FullName}.");
        }

        if (options.MaxRepairAttempts < 0)
        {
            failures.Add($"{ReqMapperAgentsOptions.SectionName}:{nameof(options.MaxRepairAttempts)} must be zero or more.");
        }

        if (options.MaxSuggestionInputSkills < 2)
        {
            failures.Add($"{ReqMapperAgentsOptions.SectionName}:{nameof(options.MaxSuggestionInputSkills)} must be at least 2, because a group needs two skills.");
        }

        if (options.MaxWhatIfChanges is < 1 or > WhatIfParseLimits.MaxChanges)
        {
            failures.Add($"{ReqMapperAgentsOptions.SectionName}:{nameof(options.MaxWhatIfChanges)} must be between 1 and {WhatIfParseLimits.MaxChanges}.");
        }

        if (options.MapParallelism is < ReqMapperAgentsOptions.MinMapParallelism or > ReqMapperAgentsOptions.MaxMapParallelism)
        {
            failures.Add($"{ReqMapperAgentsOptions.SectionName}:{nameof(options.MapParallelism)} must be between {ReqMapperAgentsOptions.MinMapParallelism} and {ReqMapperAgentsOptions.MaxMapParallelism}.");
        }

        if (options.MapBatchSizePerWorker is < ReqMapperAgentsOptions.MinMapBatchSizePerWorker or > ReqMapperAgentsOptions.MaxMapBatchSizePerWorker)
        {
            failures.Add($"{ReqMapperAgentsOptions.SectionName}:{nameof(options.MapBatchSizePerWorker)} must be between {ReqMapperAgentsOptions.MinMapBatchSizePerWorker} and {ReqMapperAgentsOptions.MaxMapBatchSizePerWorker}.");
        }

        if (options.MinQuoteCharacters < 1)
        {
            failures.Add($"{ReqMapperAgentsOptions.SectionName}:{nameof(options.MinQuoteCharacters)} must be between 1 and {WhatIfParseLimits.MaxChanges}.");
        }

        if (options.MaxQuoteCharacters < options.MinQuoteCharacters)
        {
            failures.Add($"{ReqMapperAgentsOptions.SectionName}:{nameof(options.MaxQuoteCharacters)} must not be less than {nameof(options.MinQuoteCharacters)}.");
        }

        if (options.StreamedTextInterval < TimeSpan.Zero)
        {
            failures.Add($"{ReqMapperAgentsOptions.SectionName}:{nameof(options.StreamedTextInterval)} must not be negative.");
        }

        if (options.IntakeCheck.MaxSampleCharacters is < IntakeCheckOptions.MinSampleCharacters or > IntakeCheckOptions.MaxAllowedSampleCharacters)
        {
            failures.Add($"{ReqMapperAgentsOptions.SectionName}:{nameof(options.IntakeCheck)}:{nameof(options.IntakeCheck.MaxSampleCharacters)} must be between {IntakeCheckOptions.MinSampleCharacters} and {IntakeCheckOptions.MaxAllowedSampleCharacters}.");
        }

        if (options.SwapSuggester.MaxPoolSkillNames is < SwapSuggesterOptions.MinPoolSkillNames or > SwapSuggesterOptions.MaxAllowedPoolSkillNames)
        {
            failures.Add($"{ReqMapperAgentsOptions.SectionName}:{nameof(options.SwapSuggester)}:{nameof(options.SwapSuggester.MaxPoolSkillNames)} must be between {SwapSuggesterOptions.MinPoolSkillNames} and {SwapSuggesterOptions.MaxAllowedPoolSkillNames}.");
        }

        if (options.BlueprintAdvisor.MaxPoolSkillNames is < BlueprintAdvisorOptions.MinPoolSkillNames or > BlueprintAdvisorOptions.MaxAllowedPoolSkillNames)
        {
            failures.Add($"{ReqMapperAgentsOptions.SectionName}:{nameof(options.BlueprintAdvisor)}:{nameof(options.BlueprintAdvisor.MaxPoolSkillNames)} must be between {BlueprintAdvisorOptions.MinPoolSkillNames} and {BlueprintAdvisorOptions.MaxAllowedPoolSkillNames}.");
        }

        if (options.BlueprintAdvisor.MaxEvidenceQuotesPerChoice is < 0 or > BlueprintAdvisorOptions.MaxAllowedEvidenceQuotesPerChoice)
        {
            failures.Add($"{ReqMapperAgentsOptions.SectionName}:{nameof(options.BlueprintAdvisor)}:{nameof(options.BlueprintAdvisor.MaxEvidenceQuotesPerChoice)} must be between 0 and {BlueprintAdvisorOptions.MaxAllowedEvidenceQuotesPerChoice}.");
        }

        ValidateExternalTools(options.ExternalTools, failures);

        foreach (string agentName in options.PromptOverrides.Keys.Where(key => AgentCatalog.All.All(agent => agent.Name != key)))
        {
            failures.Add($"{ReqMapperAgentsOptions.SectionName}:{nameof(options.PromptOverrides)} names an unknown agent '{agentName}'.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void ValidateExternalTools(ExternalToolLimitsOptions limits, List<string> failures)
    {
        string section = $"{ReqMapperAgentsOptions.SectionName}:{nameof(ReqMapperAgentsOptions.ExternalTools)}";

        if (limits.CallTimeout <= TimeSpan.Zero || limits.CallTimeout > ExternalToolLimitsOptions.MaxCallTimeout)
        {
            failures.Add($"{section}:{nameof(limits.CallTimeout)} must be more than zero and at most {ExternalToolLimitsOptions.MaxCallTimeout}.");
        }

        if (limits.MaxCallsPerStep < 1)
        {
            failures.Add($"{section}:{nameof(limits.MaxCallsPerStep)} must be at least 1.");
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
