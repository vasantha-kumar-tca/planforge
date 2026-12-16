using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Domain.Ownership;

namespace PlanForge.Infrastructure.Ownership;

/// <summary>
/// The current user inside a background job, where there is no request. The job assigns the owner
/// of the work it runs once, at the start of its scope. Until then, and in a request scope where
/// nobody assigns, this is the same user as <see cref="SingleUserCurrentUser"/> (ADR 0012, ADR 0026).
/// </summary>
public sealed class JobCurrentUser(SingleUserCurrentUser requestUser) : ICurrentUser
{
    private UserId? _assigned;

    public UserId Id => _assigned ?? requestUser.Id;

    /// <exception cref="InvalidOperationException">An owner was already assigned in this scope.</exception>
    public void Assign(UserId owner)
    {
        if (_assigned is not null)
        {
            throw new InvalidOperationException("The owner of a job scope can be assigned only once.");
        }

        _assigned = owner;
    }
}
