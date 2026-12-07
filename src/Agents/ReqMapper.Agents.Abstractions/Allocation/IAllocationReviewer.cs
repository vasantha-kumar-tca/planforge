using ReqMapper.Agents.Abstractions.Streaming;

namespace ReqMapper.Agents.Abstractions.Allocation;

/// <summary>
/// Asks the Resource Matcher to explain an allocation and suggest changes to it, on demand for one plan version
/// (ADR 0039). The model only explains and proposes: C# keeps an explanation only if it matches the allocation, and
/// re-runs every suggestion through the allocator before returning it as accepted. The model never changes an assignment.
/// </summary>
public interface IAllocationReviewer
{
    /// <summary>Explains <paramref name="request"/>'s allocation and checks the suggestions the model makes for it.</summary>
    /// <param name="request">The plan hierarchy, the allocation input and the allocation C# computed from it.</param>
    /// <param name="textSink">
    /// Receives the explanation text as the model writes it, as draft lines for display. Suggestions never reach it: they
    /// are shown only once C# has checked them. <see langword="null"/> for none; the result is the same either way.
    /// </param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>
    /// The verified review and an outcome. A missing or failing model is reported through
    /// <see cref="AllocationReviewResult.Outcome"/>, not thrown. Only the caller's own cancellation propagates.
    /// </returns>
    Task<AllocationReviewResult> ReviewAsync(AllocationReviewRequest request, IAgentTextSink? textSink, CancellationToken cancellationToken);
}
