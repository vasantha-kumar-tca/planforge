using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Contracts.Handlers.Planning;

public interface IFailPlanningRunHandler
{
    Task<Result> HandleAsync(FailPlanningRunCommand command, CancellationToken cancellationToken);
}
