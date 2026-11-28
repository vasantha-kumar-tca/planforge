using System.Net;
using System.Net.Http.Json;
using static ReqMapper.Api.IntegrationTests.SkillAliases.SkillAliasApiCalls;

namespace ReqMapper.Api.IntegrationTests.SkillAliases;

/// <summary>
/// The Day 2 demo on the real seeded sample team. This class owns its database (one fixture, one test),
/// so the real skill names ".NET", "C#" and "ASP.NET Core" can be used without clashing with other tests.
/// </summary>
public sealed class SeededTeamAliasDemoTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    [Fact]
    public async Task On_the_seeded_team_dot_net_has_one_holder_then_three_once_csharp_and_aspnet_core_are_grouped_with_it()
    {
        using HttpClient client = factory.CreateClient();
        (await HolderCountAsync(client, ".NET")).ShouldBe(1);
        (await HolderCountAsync(client, "C#")).ShouldBe(3);

        HttpResponseMessage created = await client.PostAsJsonAsync(
            Route(GroupsRoute), GroupBody(".NET", "C#", "ASP.NET Core"), Cancellation);

        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        string id = (await ReadAsync(created)).GetProperty("id").GetString()!;
        (await HolderCountAsync(client, ".NET")).ShouldBe(3);
        (await HasSkillRowAsync(client, "C#")).ShouldBeFalse();
        (await HasSkillRowAsync(client, "ASP.NET Core")).ShouldBeFalse();

        HttpResponseMessage deleted = await client.DeleteAsync(Route($"{GroupsRoute}/{id}"), Cancellation);

        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await HolderCountAsync(client, ".NET")).ShouldBe(1);
        (await HolderCountAsync(client, "C#")).ShouldBe(3);
    }
}
