using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Domain.Planning;

namespace PlanForge.Application.Tests.TestData;

/// <summary>A run repository that knows the scope of no run, so a presenter reads every plan version as made for the entire pool.</summary>
internal static class FakePlanningRunScopes
{
    public static IPlanningRunRepository Empty() => With(new Dictionary<PlanningRunId, PlanningScope>());

    /// <summary>A run repository that returns the given scopes for any lookup.</summary>
    public static IPlanningRunRepository With(IReadOnlyDictionary<PlanningRunId, PlanningScope> scopes)
    {
        IPlanningRunRepository repository = Substitute.For<IPlanningRunRepository>();
        repository.FindScopesAsync(Arg.Any<IReadOnlyCollection<PlanningRunId>>(), Arg.Any<CancellationToken>()).Returns(scopes);
        return repository;
    }
}
