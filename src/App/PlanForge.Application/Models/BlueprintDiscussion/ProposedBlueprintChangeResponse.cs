using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Application.Models.BlueprintDiscussion;

/// <summary>One change the user may accept; holder count, origin tag and gap are computed by C#, never by the model.</summary>
public sealed record ProposedBlueprintChangeResponse(
    string Layer,
    string CurrentTechnology,
    string Technology,
    string SkillName,
    string Reason,
    int PoolHolderCount,
    OriginTag OriginIfAccepted,
    bool PotentialGap);
