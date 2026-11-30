using ReqMapper.Domain.Projects;

namespace ReqMapper.Domain.Tests.Projects;

public sealed class ProjectIdTests
{
    [Fact]
    public void An_empty_guid_is_not_a_project_id()
    {
        Should.Throw<ArgumentException>(() => new ProjectId(Guid.Empty));
    }

    [Fact]
    public void A_new_id_is_not_empty_and_differs_each_time()
    {
        ProjectId first = ProjectId.New();

        first.Value.ShouldNotBe(Guid.Empty);
        first.ShouldNotBe(ProjectId.New());
    }
}
