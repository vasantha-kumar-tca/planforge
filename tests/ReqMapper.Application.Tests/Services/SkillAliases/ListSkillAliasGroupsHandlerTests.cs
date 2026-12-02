using ReqMapper.Application.Contracts.Repositories.SkillAliases;
using ReqMapper.Application.Models.SkillAliases;
using ReqMapper.Application.Services.SkillAliases;
using ReqMapper.Application.Tests.TestData;
using ReqMapper.Domain.SkillAliases;

namespace ReqMapper.Application.Tests.Services.SkillAliases;

public sealed class ListSkillAliasGroupsHandlerTests
{
    private readonly ISkillAliasGroupRepository _repository = Substitute.For<ISkillAliasGroupRepository>();
    private readonly ListSkillAliasGroupsHandler _handler;

    public ListSkillAliasGroupsHandlerTests() => _handler = new ListSkillAliasGroupsHandler(_repository);

    [Fact]
    public async Task Listing_returns_groups_of_every_status_ordered_by_name_ignoring_case()
    {
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns(new[]
        {
            GroupBuilder.Rejected("sql", "Postgres"),
            GroupBuilder.Confirmed(".NET", "C#"),
            GroupBuilder.Suggested("Azure", "Azure DevOps"),
        });

        IReadOnlyList<SkillAliasGroupResponse> result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        result.Select(group => $"{group.CanonicalName}: {group.Status}")
            .ShouldBe([".NET: Confirmed", "Azure: Suggested", "sql: Rejected"]);
        result[0].Aliases.ShouldBe(["C#"]);
    }

    [Fact]
    public async Task Listing_with_no_groups_returns_an_empty_list()
    {
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<SkillAliasGroup>());

        IReadOnlyList<SkillAliasGroupResponse> result = await _handler.HandleAsync(TestContext.Current.CancellationToken);

        result.ShouldBeEmpty();
    }
}
