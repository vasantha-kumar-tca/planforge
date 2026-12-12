using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Contracts.Models.Planning;

/// <summary>An external tool call an agent makes while a stage works. It is shown live and never saved.</summary>
public sealed record PlanningExternalCall(ExternalCallResponse Call) : PlanningRunEvent
{
    public override PlanningRunId RunId => new(Call.RunId);
}
