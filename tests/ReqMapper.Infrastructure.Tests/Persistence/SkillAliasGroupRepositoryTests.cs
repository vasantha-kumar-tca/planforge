using Microsoft.EntityFrameworkCore;
using Npgsql;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.SkillAliases;
using ReqMapper.Infrastructure.Persistence;
using ReqMapper.Infrastructure.Persistence.Repositories;
using ReqMapper.Infrastructure.Tests.TestData;

namespace ReqMapper.Infrastructure.Tests.Persistence;

public sealed class SkillAliasGroupRepositoryTests(PostgresDatabaseFixture database) : IClassFixture<PostgresDatabaseFixture>
{
    private static readonly string[] _entryOrderAliasNames = ["Zebra", "Azure"];
    private static readonly DateTimeOffset _now = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);

    // Each test has its own owner, so tests sharing the class database never see each other's rows.
    private readonly UserId _owner = TestOwners.Fresh();

    [Fact]
    public async Task A_saved_group_is_read_back_with_every_field_and_the_aliases_in_entry_order()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SkillAliasGroup group = Suggested(_owner, ".NET", "Zebra", "ASP.NET Core", "c#", "Azure");
        await Save(group, ct);

        SkillAliasGroup? loaded = await Find(_owner, group.Id, ct);

        loaded.ShouldNotBeNull();
        loaded.Id.ShouldBe(group.Id);
        loaded.OwnerId.ShouldBe(_owner);
        loaded.Status.ShouldBe(SkillAliasGroupStatus.Suggested);
        loaded.CanonicalName.DisplayName.ShouldBe(".NET");
        loaded.CanonicalName.Key.ShouldBe(".NET");
        loaded.Aliases.Select(alias => alias.DisplayName).ShouldBe(["Zebra", "ASP.NET Core", "c#", "Azure"]);
        loaded.Aliases[2].Key.ShouldBe("C#");
        loaded.CreatedAt.ShouldBe(_now);
        loaded.UpdatedAt.ShouldBe(_now);
    }

    [Fact]
    public async Task List_returns_every_status_with_the_aliases_in_entry_order()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await Save(Suggested(_owner, "A", "Zebra", "Azure"), ct);
        SkillAliasGroup rejected = Suggested(_owner, "B", "Zebra", "Azure");
        rejected.Reject(_now).IsSuccess.ShouldBeTrue();
        await Save(rejected, ct);
        await Save(SkillAliasGroup.CreateConfirmed(_owner, Definition("C", "Zebra", "Azure"), _now), ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        IReadOnlyList<SkillAliasGroup> groups = await new SkillAliasGroupRepository(context).ListAsync(ct);

        groups.Select(group => group.Status).Order().ShouldBe(
            [SkillAliasGroupStatus.Suggested, SkillAliasGroupStatus.Confirmed, SkillAliasGroupStatus.Rejected]);
        groups.ShouldAllBe(group => group.Aliases.Select(alias => alias.DisplayName).SequenceEqual(_entryOrderAliasNames));
    }

    [Fact]
    public async Task An_edit_and_a_confirm_are_stored_with_the_new_names_order_status_and_time()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SkillAliasGroup group = Suggested(_owner, ".NET", "C#", "ASP.NET Core");
        await Save(group, ct);
        DateTimeOffset later = _now.AddHours(2);

        await using (ReqMapperDbContext context = database.CreateContext(_owner))
        {
            var repository = new SkillAliasGroupRepository(context);
            SkillAliasGroup tracked = (await repository.FindAsync(group.Id, ct)) ?? throw new InvalidOperationException("The group was saved.");
            tracked.Edit(Definition("dotnet", "ASP.NET Core", "C#", "F#"), later).IsSuccess.ShouldBeTrue();
            tracked.Confirm(later).IsSuccess.ShouldBeTrue();
            await repository.SaveChangesAsync(ct);
        }

        SkillAliasGroup? loaded = await Find(_owner, group.Id, ct);
        loaded.ShouldNotBeNull();
        loaded.CanonicalName.DisplayName.ShouldBe("dotnet");
        loaded.Aliases.Select(alias => alias.DisplayName).ShouldBe(["ASP.NET Core", "C#", "F#"]);
        loaded.Status.ShouldBe(SkillAliasGroupStatus.Confirmed);
        loaded.CreatedAt.ShouldBe(_now);
        loaded.UpdatedAt.ShouldBe(later);
        (await CountAliasRows(group.Id, ct)).ShouldBe(3);
    }

    [Fact]
    public async Task Position_counts_the_aliases_from_zero_in_entry_order()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SkillAliasGroup group = Suggested(_owner, ".NET", "C#", "ASP.NET Core", "F#");
        await Save(group, ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        List<int> positions = await context.Database
            .SqlQuery<int>($"""SELECT "Position" AS "Value" FROM "SkillAliasGroupSkills" WHERE "SkillAliasGroupId" = {group.Id.Value} ORDER BY "Position" """)
            .ToListAsync(ct);

        positions.ShouldBe([0, 1, 2]);
    }

    [Fact]
    public async Task Removing_a_group_removes_its_alias_rows()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SkillAliasGroup group = Suggested(_owner, ".NET", "C#", "F#");
        await Save(group, ct);

        await Remove(_owner, group.Id, ct);

        (await Find(_owner, group.Id, ct)).ShouldBeNull();
        (await CountAliasRows(group.Id, ct)).ShouldBe(0);
    }

    [Fact]
    public async Task List_and_Find_show_only_the_current_owners_groups()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        UserId other = TestOwners.Fresh();
        SkillAliasGroup mine = Suggested(_owner, "Mine", "A");
        SkillAliasGroup theirs = Suggested(other, "Theirs", "B");
        await Save(mine, ct);
        await Save(theirs, ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        var repository = new SkillAliasGroupRepository(context);

        (await repository.ListAsync(ct)).Select(group => group.CanonicalName.DisplayName).ShouldBe(["Mine"]);
        (await repository.FindAsync(theirs.Id, ct)).ShouldBeNull();
    }

    [Fact]
    public async Task Another_owner_cannot_remove_a_group_because_it_cannot_find_it()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SkillAliasGroup group = Suggested(_owner, ".NET", "C#");
        await Save(group, ct);

        await Remove(TestOwners.Fresh(), group.Id, ct);

        (await Find(_owner, group.Id, ct)).ShouldNotBeNull();
    }

    [Fact]
    public async Task The_database_rejects_the_same_alias_twice_even_when_written_around_the_domain()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SkillAliasGroup group = Suggested(_owner, ".NET", "C#");
        await Save(group, ct);

        await using ReqMapperDbContext context = database.CreateContext(_owner);
        Func<Task> insertDuplicateKey = () => context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "SkillAliasGroupSkills" ("SkillAliasGroupId", "DisplayName", "Key", "Position")
            VALUES ({group.Id.Value}, 'c#', 'C#', 99)
            """,
            ct);

        PostgresException error = await insertDuplicateKey.ShouldThrowAsync<PostgresException>();
        error.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    private static AliasGroupDefinition Definition(string canonical, params string[] aliases) =>
        AliasGroupDefinition.Create(canonical, aliases).Value;

    private static SkillAliasGroup Suggested(UserId owner, string canonical, params string[] aliases) =>
        SkillAliasGroup.Suggest(owner, Definition(canonical, aliases), _now);

    private async Task Save(SkillAliasGroup group, CancellationToken ct)
    {
        await using ReqMapperDbContext context = database.CreateContext(group.OwnerId);
        var repository = new SkillAliasGroupRepository(context);
        repository.Add(group);
        await repository.SaveChangesAsync(ct);
    }

    private async Task<SkillAliasGroup?> Find(UserId owner, SkillAliasGroupId id, CancellationToken ct)
    {
        await using ReqMapperDbContext context = database.CreateContext(owner);
        return await new SkillAliasGroupRepository(context).FindAsync(id, ct);
    }

    private async Task Remove(UserId owner, SkillAliasGroupId id, CancellationToken ct)
    {
        await using ReqMapperDbContext context = database.CreateContext(owner);
        var repository = new SkillAliasGroupRepository(context);
        SkillAliasGroup? tracked = await repository.FindAsync(id, ct);
        if (tracked is not null)
        {
            repository.Remove(tracked);
            await repository.SaveChangesAsync(ct);
        }
    }

    private async Task<int> CountAliasRows(SkillAliasGroupId id, CancellationToken ct)
    {
        await using ReqMapperDbContext context = database.CreateContext(_owner);
        return await context.Database
            .SqlQuery<int>($"""SELECT COUNT(*)::int AS "Value" FROM "SkillAliasGroupSkills" WHERE "SkillAliasGroupId" = {id.Value}""")
            .SingleAsync(ct);
    }
}
