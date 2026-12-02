using ReqMapper.Agents.Abstractions.Matching;

namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>
/// The member who owns a story: the person with the most assigned hours in it. Owning a story uses no capacity.
/// </summary>
/// <param name="StoryId">The story.</param>
/// <param name="MemberId">The owner.</param>
/// <param name="StoryHours">The hours of the owner on the tasks of the story.</param>
public sealed record StoryOwner(string StoryId, MemberId MemberId, decimal StoryHours);
