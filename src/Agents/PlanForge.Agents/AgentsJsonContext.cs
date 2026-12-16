using System.Text.Json.Serialization;
using PlanForge.Agents.Abstractions.BlueprintDiscussion;
using PlanForge.Agents.Abstractions.SwapSuggestions;
using PlanForge.Agents.Abstractions.WhatIf;
using PlanForge.Agents.Agents.BlueprintAdvisor;
using PlanForge.Agents.Agents.GapRiskReviewer;
using PlanForge.Agents.Agents.IntakeChecker;
using PlanForge.Agents.Agents.RequirementsAnalyst;
using PlanForge.Agents.Agents.ResourceMatcher;
using PlanForge.Agents.Agents.SkillAliasSuggester;
using PlanForge.Agents.Agents.SolutionArchitect;
using PlanForge.Agents.Agents.SwapSuggester;
using PlanForge.Agents.Agents.TaskDecomposer;
using PlanForge.Agents.Agents.WhatIfParser;

namespace PlanForge.Agents;

/// <summary>
/// Source-generated serialisation of the library's internal, model-shaped records. It is strict on purpose:
/// a null where the record forbids one, or a property marked required that is missing, makes the answer unusable, which starts a repair.
/// The same context produces the JSON schema sent to the model.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(AdvisorChoiceView[]), TypeInfoPropertyName = "AdvisorChoiceViewArray")]
[JsonSerializable(typeof(AliasProposal))]
[JsonSerializable(typeof(AllocationCommentary))]
[JsonSerializable(typeof(ArchitectDigest))]
[JsonSerializable(typeof(BlueprintAdviceProposal))]
[JsonSerializable(typeof(BlueprintDiscussionTurn[]), TypeInfoPropertyName = "BlueprintDiscussionTurnArray")]
[JsonSerializable(typeof(BlueprintProposal))]
[JsonSerializable(typeof(BlueprintLayerChoice[]), TypeInfoPropertyName = "BlueprintLayerChoiceArray")]
[JsonSerializable(typeof(ChunkAnalysis))]
[JsonSerializable(typeof(DecomposerBlueprint))]
[JsonSerializable(typeof(IntakeDocumentView[]), TypeInfoPropertyName = "IntakeDocumentViewArray")]
[JsonSerializable(typeof(IntakeVerdict))]
[JsonSerializable(typeof(MatcherAllocation))]
[JsonSerializable(typeof(MatcherMember[]), TypeInfoPropertyName = "MatcherMemberArray")]
[JsonSerializable(typeof(MatcherPlan))]
[JsonSerializable(typeof(PlanHierarchyProposal))]
[JsonSerializable(typeof(RiskFindingsView))]
[JsonSerializable(typeof(RiskReviewProposal))]
[JsonSerializable(typeof(SwapChatTurn[]), TypeInfoPropertyName = "SwapChatTurnArray")]
[JsonSerializable(typeof(SwapCurrentChoice))]
[JsonSerializable(typeof(SwapProposal))]
[JsonSerializable(typeof(WhatIfProposal))]
[JsonSerializable(typeof(WhatIfTaskRef[]), TypeInfoPropertyName = "WhatIfTaskRefArray")]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(string[]))]
internal sealed partial class AgentsJsonContext : JsonSerializerContext;
