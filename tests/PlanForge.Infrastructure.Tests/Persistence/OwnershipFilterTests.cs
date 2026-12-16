using PlanForge.Domain.Ownership;
using PlanForge.Domain.ResourcePool;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Infrastructure.Persistence.Repositories;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests.Persistence;

/// <summary>ADR 0012, AC 11: one owner cannot see, load or change another owner's members.</summary>
public sealed class OwnershipFilterTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private readonly UserId _alice = TestOwners.Fresh();
    private readonly UserId _bob = TestOwners.Fresh();

    [Fact]
    public async Task List_returns_only_the_members_of_the_current_owner()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await Save(MemberBuilder.Valid(_alice, "Alice's member"), ct);
        await Save(MemberBuilder.Valid(_bob, "Bob's member"), ct);

        IReadOnlyList<TeamMember> seenByBob = await List(_bob, ct);
        IReadOnlyList<TeamMember> seenByAlice = await List(_alice, ct);

        seenByBob.Select(member => member.Name).ShouldBe(["Bob's member"]);
        seenByAlice.Select(member => member.Name).ShouldBe(["Alice's member"]);
    }

    [Fact]
    public async Task Find_does_not_return_another_owners_member()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TeamMember alices = MemberBuilder.Valid(_alice);
        await Save(alices, ct);

        await using PlanForgeDbContext bobsContext = database.CreateContext(_bob);
        TeamMember? found = await new TeamMemberRepository(bobsContext).FindAsync(alices.Id, ct);

        found.ShouldBeNull();
    }

    [Fact]
    public async Task Another_owner_cannot_delete_a_member_because_it_cannot_find_it()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        TeamMember alices = MemberBuilder.Valid(_alice);
        await Save(alices, ct);

        await using (PlanForgeDbContext bobsContext = database.CreateContext(_bob))
        {
            TeamMember? found = await new TeamMemberRepository(bobsContext).FindAsync(alices.Id, ct);
            found.ShouldBeNull();
        }

        (await List(_alice, ct)).Count.ShouldBe(1);
    }

    [Fact]
    public async Task One_context_follows_its_own_owner_and_not_the_owner_of_a_context_built_earlier()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await Save(MemberBuilder.Valid(_alice, "Alice's member"), ct);
        await Save(MemberBuilder.Valid(_bob, "Bob's member"), ct);

        await using PlanForgeDbContext aliceContext = database.CreateContext(_alice);
        await using PlanForgeDbContext bobContext = database.CreateContext(_bob);
        IReadOnlyList<TeamMember> first = await new TeamMemberRepository(aliceContext).ListAsync(ct);
        IReadOnlyList<TeamMember> second = await new TeamMemberRepository(bobContext).ListAsync(ct);
        IReadOnlyList<TeamMember> third = await new TeamMemberRepository(aliceContext).ListAsync(ct);

        first.Single().Name.ShouldBe("Alice's member");
        second.Single().Name.ShouldBe("Bob's member");
        third.Single().Name.ShouldBe("Alice's member");
    }

    private async Task Save(TeamMember member, CancellationToken ct)
    {
        await using PlanForgeDbContext context = database.CreateContext(member.OwnerId);
        var repository = new TeamMemberRepository(context);
        repository.Add(member);
        await repository.SaveChangesAsync(ct);
    }

    private async Task<IReadOnlyList<TeamMember>> List(UserId owner, CancellationToken ct)
    {
        await using PlanForgeDbContext context = database.CreateContext(owner);
        return await new TeamMemberRepository(context).ListAsync(ct);
    }
}
