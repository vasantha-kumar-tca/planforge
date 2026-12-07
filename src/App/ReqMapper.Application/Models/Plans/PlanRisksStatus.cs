namespace ReqMapper.Application.Models.Plans;

/// <summary>Whether the risk reviewer's review of a plan version is stored. A version with no findings is Ready: there is nothing to explain.</summary>
public enum PlanRisksStatus
{
    NotRequested,
    Ready,
}
