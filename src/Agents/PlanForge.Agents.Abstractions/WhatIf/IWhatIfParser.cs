namespace PlanForge.Agents.Abstractions.WhatIf;

/// <summary>
/// Asks a model to read one What-If sentence ("Rahul is on leave for two weeks") and say which staffing changes it
/// describes. The model only reads: the library verifies the shape of its answer, and the host resolves names,
/// computes hours, checks every change and decides what to apply.
/// </summary>
public interface IWhatIfParser
{
    /// <summary>Reads the message in <paramref name="request"/> into proposed changes.</summary>
    /// <param name="request">The message, the people and the tasks the model may refer to.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>
    /// The changes and an outcome. A missing or failing model, or an unusable answer, is reported through
    /// <see cref="WhatIfParse.Outcome"/>, not thrown.
    /// </returns>
    Task<WhatIfParse> ParseAsync(WhatIfParseRequest request, CancellationToken cancellationToken);
}
