using ReqMapper.Domain.ResourcePool;
using ReqMapper.Infrastructure.Agents;

namespace ReqMapper.Infrastructure.Tests.Agents;

public sealed class DomainSkillNameNormaliserTests
{
    [Theory]
    [InlineData(" c#  ", "C#")]
    [InlineData("asp.net   core", "ASP.NET CORE")]
    public void The_key_is_the_one_the_domain_computes(string name, string expectedKey)
    {
        string key = new DomainSkillNameNormaliser().ToKey(name);

        key.ShouldBe(expectedKey);
        key.ShouldBe(SkillName.ToKey(name));
    }
}
