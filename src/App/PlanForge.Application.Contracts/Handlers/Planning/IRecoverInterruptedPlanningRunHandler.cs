using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Contracts.Handlers.Planning;

public interface IRecoverInterruptedPlanningRunHandler
{
    Task<Result> HandleAsync(RecoverInterruptedPlanningRunCommand command, CancellationToken cancellationToken);
}
