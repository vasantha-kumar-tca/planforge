using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Infrastructure.Persistence;
using ReqMapper.Infrastructure.Planning;
using ReqMapper.Infrastructure.Tests.Persistence;
using ReqMapper.Infrastructure.Tests.TestData;

namespace ReqMapper.Infrastructure.Tests.Planning;

public sealed class PlanningRecoveryQueriesTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    [Fact]
    public async Task Running_runs_of_every_owner_are_listed_and_finished_runs_are_not()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        UserId first = TestOwners.Fresh();
        UserId second = TestOwners.Fresh();
        PlanningRun running = await SaveRunAsync(first, finish: null, ct);
        PlanningRun otherOwnersRunning = await SaveRunAsync(second, finish: null, ct);
        PlanningRun completed = await SaveRunAsync(first, run => run.CompletePlan(PlanningData.Now), ct);
        PlanningRun failed = await SaveRunAsync(second, run => run.Fail("Unexpected", "Stopped.", PlanningData.Now), ct);

        IReadOnlyList<PlanningRunRef> listed = await ListRunningAsync(ct);

        listed.ShouldContain(new PlanningRunRef(running.Id, first));
        listed.ShouldContain(new PlanningRunRef(otherOwnersRunning.Id, second));
        listed.Select(entry => entry.RunId).ShouldNotContain(completed.Id);
        listed.Select(entry => entry.RunId).ShouldNotContain(failed.Id);
    }

    private async Task<IReadOnlyList<PlanningRunRef>> ListRunningAsync(CancellationToken ct)
    {
        await using ReqMapperDbContext context = database.CreateContext(TestOwners.Fresh());
        return await new PlanningRecoveryQueries(context).ListRunningAsync(ct);
    }

    private async Task<PlanningRun> SaveRunAsync(UserId owner, Action<PlanningRun>? finish, CancellationToken ct)
    {
        Project project = await PlanningData.SaveProjectAsync(database, owner, ct);
        PlanningRun run = PlanningData.Run(owner, project.Id);
        finish?.Invoke(run);
        await PlanningData.SaveAsync(database, owner, run, ct);
        return run;
    }
}
