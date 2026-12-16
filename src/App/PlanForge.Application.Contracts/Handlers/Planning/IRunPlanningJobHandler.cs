using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Contracts.Handlers.Planning;

public interface IRunPlanningJobHandler
{
    Task<Result> HandleAsync(RunPlanningJobCommand command, CancellationToken cancellationToken);
}
