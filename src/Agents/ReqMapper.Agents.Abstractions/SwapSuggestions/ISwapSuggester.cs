namespace ReqMapper.Agents.Abstractions.SwapSuggestions;

/// <summary>
/// Asks a model for alternative technologies for one blueprint layer, as one turn of a short conversation the
/// host keeps. The model only proposes: the library cleans every proposal and counts the pool's holders of
/// each skill, and the host decides what the user may pick.
/// </summary>
public interface ISwapSuggester
{
    /// <summary>Suggests alternatives for the layer in <paramref name="request"/>.</summary>
    /// <param name="request">The layer, the blueprint around it, the earlier turns and the new message.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>
    /// The cleaned suggestions and an outcome. A missing or failing model, or an unusable answer, is reported through
    /// <see cref="SwapSuggestions.Outcome"/>, not thrown.
    /// </returns>
    Task<SwapSuggestions> SuggestAsync(SwapSuggestionRequest request, CancellationToken cancellationToken);
}
