using System.Text.Json.Serialization;
using ReqMapper.Agents.Abstractions.BlueprintDiscussion;
using ReqMapper.Agents.Abstractions.SwapSuggestions;
using ReqMapper.Agents.Abstractions.WhatIf;
using ReqMapper.Agents.Agents.BlueprintAdvisor;
using ReqMapper.Agents.Agents.GapRiskReviewer;
using ReqMapper.Agents.Agents.IntakeChecker;
using ReqMapper.Agents.Agents.RequirementsAnalyst;
using ReqMapper.Agents.Agents.ResourceMatcher;
using ReqMapper.Agents.Agents.SkillAliasSuggester;
using ReqMapper.Agents.Agents.SolutionArchitect;
using ReqMapper.Agents.Agents.SwapSuggester;
using ReqMapper.Agents.Agents.TaskDecomposer;
using ReqMapper.Agents.Agents.WhatIfParser;

namespace ReqMapper.Agents;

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
