namespace ReqMapper.Application.Models.Plans;

/// <summary>Whether a plan version has stored commentary. "Unavailable" is a client state after a failed request, not a stored one.</summary>
public enum PlanCommentaryStatus
{
    NotRequested,
    Ready,
}
