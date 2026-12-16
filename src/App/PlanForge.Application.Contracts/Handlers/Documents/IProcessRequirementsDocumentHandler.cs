using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Contracts.Handlers.Documents;

public interface IProcessRequirementsDocumentHandler
{
    Task<Result> HandleAsync(ProcessRequirementsDocumentCommand command, CancellationToken cancellationToken);
}
