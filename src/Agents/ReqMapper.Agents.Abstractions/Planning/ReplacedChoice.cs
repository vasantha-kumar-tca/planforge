namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>The choice a swap by the user replaced, kept so the review shows what changed.</summary>
/// <param name="Technology">The technology the architect proposed.</param>
/// <param name="Origin">Its origin tag.</param>
/// <param name="MandatedSwapConfirmed">Whether the user confirmed swapping away a mandated technology.</param>
public sealed record ReplacedChoice(string Technology, OriginTag Origin, bool MandatedSwapConfirmed);
