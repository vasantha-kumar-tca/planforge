namespace ReqMapper.Application.Models.Planning;

/// <summary>
/// One source's use in a step. <paramref name="Calls"/> counts every call including refused ones; <paramref name="Refused"/>
/// and <paramref name="Failed"/> are subsets. <paramref name="Unavailable"/> means the server could not be reached.
/// </summary>
public sealed record ExternalSourceUsageResponse(string SourceName, string SourceDisplayName, int Calls, int Refused, int Failed, bool Unavailable);
