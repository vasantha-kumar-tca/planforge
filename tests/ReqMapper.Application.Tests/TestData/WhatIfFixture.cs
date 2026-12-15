using Microsoft.Extensions.Time.Testing;
using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.WhatIf;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Contracts.Repositories.Projects;
using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Helpers.WhatIf;
using ReqMapper.Application.Models.WhatIf;
using ReqMapper.Application.Services.WhatIf;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Tests.TestData;

/// <summary>
/// The What-If handlers wired over real helpers with only the ports faked. The plan is version 1 of <see cref="PlanVersionBuilder"/>
/// with Rahul Mehta (40 h a week, 8 project weeks) as its one member; the allocator returns the plan's own allocation unless a test
/// scripts another.
/// </summary>
internal sealed class WhatIfFixture
{
    public WhatIfFixture()
    {
        Rahul = MemberBuilder.Valid("Rahul Mehta");
        Stored = PlanVersionBuilder.First(memberId: Rahul.Id.Value);
        Team = [Rahul];

        Projects.FindAsync(Stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(ProjectBuilder.Valid());
        Plans.FindAsync(Stored.Version.ProjectId, Stored.Version.Id, Arg.Any<CancellationToken>()).Returns(Stored);
        Plans.NextNumberAsync(Stored.Version.ProjectId, Arg.Any<CancellationToken>()).Returns(2);
        Plans.TryAddAsync(Arg.Any<PlanVersion>(), Arg.Any<PlanContent>(), Arg.Any<CancellationToken>()).Returns(true);
        TeamRepository.ListAsync(Arg.Any<CancellationToken>()).Returns(_ => Team);
        Allocator.Allocate(Arg.Any<AllocationRequest>()).Returns(_ => Allocation);
        Normaliser.ToKey(Arg.Any<string>()).Returns(call => call.Arg<string>().Trim().ToUpperInvariant());

        var builder = new WhatIfPreviewBuilder(
            TeamRepository,
            new WhatIfChangeChecker(TestPolicy.Standard),
            new WhatIfContentEditor(Normaliser),
            new WhatIfImpactCalculator(Allocator));
        var writer = new NextPlanVersionWriter(
            Projects,
            Plans,
            Runs,
            Allocator,
            PlanRiskFinderBuilder.Create(),
            new PlanVersionPresenter(TeamRepository, FakeSkillAliasGroups.Empty(), Plans, FakePlanningRunScopes.Empty(), PlanRiskFinderBuilder.Create()),
            Time);
        var loader = new WhatIfBaseVersionLoader(writer, Plans);
        Parse = new ParseWhatIfHandler(loader, builder, Parser);
        Check = new CheckWhatIfHandler(loader, builder);
        Apply = new ApplyWhatIfHandler(loader, builder, writer);
        Allocation = Stored.Content.Allocation;
    }

    public TeamMember Rahul { get; }

    public StoredPlanVersion Stored { get; }

    public IReadOnlyList<TeamMember> Team { get; set; }

    public AllocationResult Allocation { get; set; }

    public IProjectRepository Projects { get; } = Substitute.For<IProjectRepository>();

    public IPlanVersionRepository Plans { get; } = Substitute.For<IPlanVersionRepository>();

    public IPlanningRunRepository Runs { get; } = Substitute.For<IPlanningRunRepository>();

    public ITeamMemberRepository TeamRepository { get; } = Substitute.For<ITeamMemberRepository>();

    public IPlanAllocator Allocator { get; } = Substitute.For<IPlanAllocator>();

    public IWhatIfParser Parser { get; } = Substitute.For<IWhatIfParser>();

    public ISkillNameNormaliser Normaliser { get; } = Substitute.For<ISkillNameNormaliser>();

    public FakeTimeProvider Time { get; } = new(ProjectBuilder.Now.AddDays(1));

    public ParseWhatIfHandler Parse { get; }

    public CheckWhatIfHandler Check { get; }

    public ApplyWhatIfHandler Apply { get; }

    public Guid ProjectId => Stored.Version.ProjectId.Value;

    public Guid VersionId => Stored.Version.Id.Value;

    public static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>The parser answers with these changes.</summary>
    public void ParserReads(params ParsedWhatIfChange[] changes) =>
        Parser.ParseAsync(Arg.Any<WhatIfParseRequest>(), Arg.Any<CancellationToken>())
            .Returns(new WhatIfParse(WhatIfParseOutcome.Completed, changes, false));

    /// <summary>The allocation after a change: this member has these assigned hours and these tasks are unassigned.</summary>
    public void AllocatorGives(decimal assignedHours, params UnassignedTask[] unassigned) =>
        Allocation = new AllocationResult(
            Stored.Content.Allocation.Assignments,
            unassigned,
            [new MemberLoad(new Agents.Abstractions.Matching.MemberId(Rahul.Id.Value), PlanVersionBuilder.AvailableHours, assignedHours)],
            Stored.Content.Allocation.StoryOwners);

    public Task<Result<WhatIfPreviewResponse>> ParseAsync(string message) =>
        Parse.HandleAsync(new ParseWhatIfCommand(ProjectId, VersionId, message), Token);
}
