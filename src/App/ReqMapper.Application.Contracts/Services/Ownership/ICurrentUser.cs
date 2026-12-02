using ReqMapper.Domain.Ownership;

namespace ReqMapper.Application.Contracts.Services.Ownership;

/// <summary>
/// Port: who is making the request. Infrastructure supplies it (ADR 0012); v1 always returns the
/// one built-in user.
/// </summary>
public interface ICurrentUser
{
    UserId Id { get; }
}
