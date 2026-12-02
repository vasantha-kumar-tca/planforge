using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Contracts.Handlers.Documents;

public interface IProcessRequirementsDocumentHandler
{
    Task<Result> HandleAsync(ProcessRequirementsDocumentCommand command, CancellationToken cancellationToken);
}
