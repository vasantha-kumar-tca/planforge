using Microsoft.Extensions.Time.Testing;
using ReqMapper.Application.Contracts.Repositories.SkillAliases;
using ReqMapper.Application.Models.SkillAliases;
using ReqMapper.Application.Services.SkillAliases;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Results;
using ReqMapper.Domain.SkillAliases;
using ReqMapper.Infrastructure.Persistence.Repositories;
using ReqMapper.Infrastructure.Persistence;
using ReqMapper.Infrastructure.Tests.TestData;

namespace ReqMapper.Infrastructure.Tests.Persistence;

/// <summary>
/// The owner's right to change confirmed groups must make "check for overlap, then save" atomic
/// (the advisory lock in <see cref="ConfirmedGroupsChange"/>).
/// </summary>
public sealed class ConfirmedGroupsChangeTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private static readonly DateTimeOffset _now = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _blockedCheckDuration = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan _generousLimit = TimeSpan.FromSeconds(30);

    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task A_second_confirm_waits_for_the_first_and_then_sees_its_overlap_as_a_conflict()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SkillAliasGroup first = await SaveSuggested(_owner, "Csharp", ct, "C#");
        SkillAliasGroup second = await SaveSuggested(_owner, "Sharp", ct, "C#");

        await using ReqMapperDbContext holderContext = database.CreateContext(_owner);
        var holderRepository = new SkillAliasGroupRepository(holderContext);
        await using IConfirmedGroupsChange held = await holderRepository.BeginConfirmedGroupsChangeAsync(ct);

        Task<Result<SkillAliasGroupResponse>> waiting = ConfirmAsync(_owner, second.Id, ct);
        await WaitingStaysBlocked(waiting, ct);

        SkillAliasGroup tracked = (await holderRepository.FindAsync(first.Id, ct)) ?? throw new InvalidOperationException("The group was saved.");
        tracked.Confirm(_now).IsSuccess.ShouldBeTrue();
        await held.CommitAsync(ct);

        Result<SkillAliasGroupResponse> result = await waiting.WaitAsync(_generousLimit, ct);
        ResultError error = result.Errors.ShouldHaveSingleItem();
        error.Type.ShouldBe(ErrorType.Conflict);
        error.Code.ShouldBe("SkillAliases.SkillAlreadyInConfirmedGroup");
    }

    [Fact]
    public async Task Two_overlapping_confirms_started_together_let_exactly_one_succeed()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SkillAliasGroup first = await SaveSuggested(_owner, "Csharp", ct, "C#");
        SkillAliasGroup second = await SaveSuggested(_owner, "Sharp", ct, "C#");

        Result<SkillAliasGroupResponse>[] results = await Task.WhenAll(
            ConfirmAsync(_owner, first.Id, ct), ConfirmAsync(_owner, second.Id, ct));

        results.Count(result => result.IsSuccess).ShouldBe(1);
        Result<SkillAliasGroupResponse> failed = results.Single(result => result.IsFailure);
        failed.Errors.ShouldHaveSingleItem().Type.ShouldBe(ErrorType.Conflict);
    }

    [Fact]
    public async Task Another_owner_is_not_blocked_while_one_owner_holds_the_right_to_change()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        UserId other = TestOwners.Fresh();
        SkillAliasGroup othersGroup = await SaveSuggested(other, "Csharp", ct, "C#");

        await using ReqMapperDbContext holderContext = database.CreateContext(_owner);
        await using IConfirmedGroupsChange held = await new SkillAliasGroupRepository(holderContext).BeginConfirmedGroupsChangeAsync(ct);

        Result<SkillAliasGroupResponse> result = await ConfirmAsync(other, othersGroup.Id, ct).WaitAsync(_generousLimit, ct);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Disposing_without_a_commit_discards_the_changes_and_frees_the_owner()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SkillAliasGroup group = await SaveSuggested(_owner, "Csharp", ct, "C#");

        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            var repository = new SkillAliasGroupRepository(context);
            await using IConfirmedGroupsChange change = await repository.BeginConfirmedGroupsChangeAsync(ct);
            SkillAliasGroup tracked = (await repository.FindAsync(group.Id, ct)) ?? throw new InvalidOperationException("The group was saved.");
            tracked.Confirm(_now).IsSuccess.ShouldBeTrue();
        }

        await using ReqMapperDbContext reading = database.CreateContext(_owner);
        SkillAliasGroup? loaded = await new SkillAliasGroupRepository(reading).FindAsync(group.Id, ct);
        loaded.ShouldNotBeNull().Status.ShouldBe(SkillAliasGroupStatus.Suggested);
        (await ConfirmAsync(_owner, group.Id, ct).WaitAsync(_generousLimit, ct)).IsSuccess.ShouldBeTrue();
    }

    private async Task<Result<SkillAliasGroupResponse>> ConfirmAsync(UserId owner, SkillAliasGroupId id, CancellationToken ct)
    {
        await using ReqMapperDbContext context = database.CreateContext(owner);
        var handler = new ConfirmSkillAliasGroupHandler(new SkillAliasGroupRepository(context), new FakeTimeProvider(_now));
        return await handler.HandleAsync(new ConfirmSkillAliasGroupCommand(id.Value), ct);
    }

    // A negative check has to wait for something to not happen; the positive outcome is asserted afterwards.
    private static async Task WaitingStaysBlocked(Task task, CancellationToken ct)
    {
        Task finished = await Task.WhenAny(task, Task.Delay(_blockedCheckDuration, ct));
        finished.ShouldNotBeSameAs(task, "the second confirm must wait for the owner's right to change");
    }

    private async Task<SkillAliasGroup> SaveSuggested(UserId owner, string canonical, CancellationToken ct, params string[] aliases)
    {
        var group = SkillAliasGroup.Suggest(owner, AliasGroupDefinition.Create(canonical, aliases).Value, _now);
        await using ReqMapperDbContext context = database.CreateContext(owner);
        var repository = new SkillAliasGroupRepository(context);
        repository.Add(group);
        await repository.SaveChangesAsync(ct);
        return group;
    }
}
