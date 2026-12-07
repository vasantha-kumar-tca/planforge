using ReqMapper.Application.Contracts.Repositories.SkillAliases;

namespace ReqMapper.Application.Tests.TestData;

/// <summary>A repository with no alias groups, so a presenter or handler that reads groups sees an empty list.</summary>
internal static class FakeSkillAliasGroups
{
    public static ISkillAliasGroupRepository Empty()
    {
        ISkillAliasGroupRepository repository = Substitute.For<ISkillAliasGroupRepository>();
        repository.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        return repository;
    }
}
