using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Contracts.Handlers.Documents;

public interface IRecoverInterruptedDocumentHandler
{
    Task<Result> HandleAsync(RecoverInterruptedDocumentCommand command, CancellationToken cancellationToken);
}
