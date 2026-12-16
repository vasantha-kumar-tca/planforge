using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Domain.Tests.Planning;

public sealed class PlanVersionErrorsTests
{
    [Fact]
    public void A_run_in_progress_is_a_conflict_with_a_stable_code()
    {
        PlanVersionErrors.RunInProgress.Code.ShouldBe("Plans.RunInProgress");
        PlanVersionErrors.RunInProgress.Type.ShouldBe(ErrorType.Conflict);
    }
}
