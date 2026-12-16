using Microsoft.Extensions.Options;
using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Domain.Ownership;

namespace PlanForge.Infrastructure.Ownership;

/// <summary>
/// The current user while the app has no sign-in: always the built-in user from configuration.
/// A multi-user version replaces this class with one that reads the signed-in user (ADR 0012).
/// </summary>
public sealed class SingleUserCurrentUser(IOptions<OwnershipOptions> options) : ICurrentUser
{
    public UserId Id { get; } = new(options.Value.BuiltInUserId);
}
