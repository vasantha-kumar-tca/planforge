namespace ReqMapper.Api.Endpoints.Plans;

/// <summary>
/// The body of a restore: the version the user sees as current. A missing value is passed on as an empty ID, which the
/// use case rejects with its own error.
/// </summary>
internal sealed record RestorePlanVersionRequest(Guid? CurrentVersionId);
