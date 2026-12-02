using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Contracts.Handlers.Planning;

public interface IRunPlanningJobHandler
{
    Task<Result> HandleAsync(RunPlanningJobCommand command, CancellationToken cancellationToken);
}
