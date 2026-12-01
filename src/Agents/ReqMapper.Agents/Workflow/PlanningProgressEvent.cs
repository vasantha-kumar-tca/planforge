using Microsoft.Agents.AI.Workflows;

namespace ReqMapper.Agents.Workflow;

/// <summary>A step of the workflow made progress. The facade maps it to a <c>StageProgressed</c> update.</summary>
/// <param name="done">How many chunks are analysed.</param>
/// <param name="total">How many chunks the run has.</param>
internal sealed class PlanningProgressEvent(int done, int total) : WorkflowEvent(data: null)
{
    public int Done { get; } = done;

    public int Total { get; } = total;
}
