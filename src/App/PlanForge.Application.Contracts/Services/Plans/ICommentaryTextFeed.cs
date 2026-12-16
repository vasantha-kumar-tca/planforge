using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Models.Progress;
using PlanForge.Domain.Planning;

namespace PlanForge.Application.Contracts.Services.Plans;

/// <summary>Port: lets a use case listen to the draft text written for one plan version's commentary.</summary>
public interface ICommentaryTextFeed
{
    /// <summary>Starts receiving the version's draft text from now on. The caller disposes the subscription.</summary>
    ProgressSubscription<CommentaryText> Subscribe(PlanVersionId versionId);
}
