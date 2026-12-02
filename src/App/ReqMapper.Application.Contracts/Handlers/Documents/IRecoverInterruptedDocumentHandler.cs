using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Contracts.Handlers.Documents;

public interface IRecoverInterruptedDocumentHandler
{
    Task<Result> HandleAsync(RecoverInterruptedDocumentCommand command, CancellationToken cancellationToken);
}
