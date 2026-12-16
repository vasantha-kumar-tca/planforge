using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Contracts.Handlers.Documents;

public interface IFailUnprocessedDocumentHandler
{
    Task<Result> HandleAsync(FailUnprocessedDocumentCommand command, CancellationToken cancellationToken);
}
