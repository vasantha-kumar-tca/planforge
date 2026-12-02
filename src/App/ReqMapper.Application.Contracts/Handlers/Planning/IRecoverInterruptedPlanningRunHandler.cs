using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Contracts.Handlers.Planning;

public interface IRecoverInterruptedPlanningRunHandler
{
    Task<Result> HandleAsync(RecoverInterruptedPlanningRunCommand command, CancellationToken cancellationToken);
}
