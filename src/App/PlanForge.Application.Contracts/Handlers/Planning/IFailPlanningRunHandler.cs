using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Contracts.Handlers.Planning;

public interface IFailPlanningRunHandler
{
    Task<Result> HandleAsync(FailPlanningRunCommand command, CancellationToken cancellationToken);
}
