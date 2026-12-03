using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Allocation;

/// <summary>
/// The library's implementation of <see cref="IPlanAllocator"/>: validates the request, then runs the deterministic
/// allocation rule and names the owner of each story. It never calls a model, so a host can call it again after any
/// change of an estimate.
/// </summary>
public sealed class PlanAllocator : IPlanAllocator
{
    /// <inheritdoc />
    public AllocationResult Allocate(AllocationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        AllocationRequestValidator.ThrowIfInvalid(request);

        AllocationResult allocation = CapacityAllocator.Allocate(request.Tasks, request.Pool, request.Policy, request.ProjectWeeks, request.Pins);

        // CapacityAllocator leaves StoryOwners empty; this is where they are set.
        return allocation with { StoryOwners = StoryOwnerSelector.Select(request.Tasks, allocation.Assignments) };
    }
}
