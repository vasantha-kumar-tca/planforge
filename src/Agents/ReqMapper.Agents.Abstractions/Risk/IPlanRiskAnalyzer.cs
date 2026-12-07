namespace ReqMapper.Agents.Abstractions.Risk;

/// <summary>
/// Finds the gaps and risks of a plan version from its allocation: tasks nobody can take, overloaded members, skills held
/// by one member and tasks that block many others. Pure and model-free, like <c>IPlanAllocator</c>, so a host can call it on
/// every read.
/// </summary>
public interface IPlanRiskAnalyzer
{
    /// <summary>Analyses <paramref name="request"/>.</summary>
    /// <param name="request">The allocation input, its result and the thresholds.</param>
    /// <returns>The findings, numbered <c>R1</c>, <c>R2</c> and so on in a fixed order.</returns>
    /// <exception cref="ArgumentException">The request is invalid: a bad allocation input or a threshold out of range.</exception>
    RiskFindings Analyse(RiskAnalysisRequest request);
}
