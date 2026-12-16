using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace PlanForge.Api.IntegrationTests.ResourcePool;

/// <summary>Every test creates its own uniquely named teams, because all tests share one database.</summary>
public sealed class TeamEndpointsTests(PlanForgeApiFactory factory) : IClassFixture<PlanForgeApiFactory>
{
    private const string TeamsRoute = "/api/resource-pool/teams";
    private const string MembersRoute = "/api/resource-pool/members";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static Uri Route(string path) => new(path, UriKind.Relative);

    private static string UniqueName(string prefix) => $"{prefix} {Guid.NewGuid().ToString("N")[..12]}";

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

    private static async Task<JsonElement> CreateTeamAsync(HttpClient client, string name)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(Route(TeamsRoute), new { name }, Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await ReadAsync(response);
    }

    private static async Task<string> CreateMemberAsync(HttpClient client, string name, string? teamId = null)
    {
        var body = new { name, weeklyCapacityHours = (decimal?)null, teamId, skills = new[] { new { name = "C#", proficiency = 4 } } };
        HttpResponseMessage response = await client.PostAsJsonAsync(Route(MembersRoute), body, Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await ReadAsync(response)).GetProperty("id").GetString().ShouldNotBeNull();
    }

    private static Task<HttpResponseMessage> SetMembersAsync(HttpClient client, string teamId, params string[] memberIds) =>
        client.PutAsJsonAsync(Route($"{TeamsRoute}/{teamId}/members"), new { memberIds }, Cancellation);

    [Fact]
    public async Task Setting_more_members_than_a_team_can_have_returns_400()
    {
        using HttpClient client = factory.CreateClient();
        string teamId = (await CreateTeamAsync(client, UniqueName("Crowded"))).GetProperty("id").GetString().ShouldNotBeNull();
        string[] tooMany = [.. Enumerable.Range(0, PlanForge.Domain.ResourcePool.ResourcePoolLimits.MaxMembersPerTeam + 1).Select(_ => Guid.NewGuid().ToString())];

        HttpResponseMessage response = await SetMembersAsync(client, teamId, tooMany);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync(response)).GetProperty("errors").GetProperty("memberIds").GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Creating_a_team_returns_201_and_the_team_is_listed_with_no_members()
    {
        using HttpClient client = factory.CreateClient();
        string name = UniqueName("Platform");

        JsonElement created = await CreateTeamAsync(client, name);

        created.GetProperty("name").GetString().ShouldBe(name);
        created.GetProperty("memberCount").GetInt32().ShouldBe(0);
        JsonElement teams = await client.GetFromJsonAsync<JsonElement>(Route(TeamsRoute), Cancellation);
        teams.EnumerateArray().ShouldContain(team => team.GetProperty("id").GetString() == created.GetProperty("id").GetString());
    }

    [Fact]
    public async Task A_name_that_repeats_in_another_case_returns_400()
    {
        using HttpClient client = factory.CreateClient();
        string name = UniqueName("Data");
        await CreateTeamAsync(client, name);

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(TeamsRoute), new { name = name.ToUpperInvariant() }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_blank_name_and_a_name_over_sixty_characters_return_400()
    {
        using HttpClient client = factory.CreateClient();

        (await client.PostAsJsonAsync(Route(TeamsRoute), new { name = "  " }, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync(Route(TeamsRoute), new { name = new string('a', 61) }, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Renaming_a_team_returns_the_new_name()
    {
        using HttpClient client = factory.CreateClient();
        string id = (await CreateTeamAsync(client, UniqueName("Old"))).GetProperty("id").GetString().ShouldNotBeNull();
        string renamed = UniqueName("New");

        HttpResponseMessage response = await client.PutAsJsonAsync(Route($"{TeamsRoute}/{id}"), new { name = renamed }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(response)).GetProperty("name").GetString().ShouldBe(renamed);
    }

    [Fact]
    public async Task Renaming_or_deleting_an_unknown_team_returns_404()
    {
        using HttpClient client = factory.CreateClient();
        string unknown = Guid.NewGuid().ToString();

        (await client.PutAsJsonAsync(Route($"{TeamsRoute}/{unknown}"), new { name = "Nobody" }, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.DeleteAsync(Route($"{TeamsRoute}/{unknown}"), Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Setting_the_members_of_a_team_moves_them_in_and_the_member_shows_its_team()
    {
        using HttpClient client = factory.CreateClient();
        JsonElement team = await CreateTeamAsync(client, UniqueName("Mobile"));
        string teamId = team.GetProperty("id").GetString().ShouldNotBeNull();
        string memberId = await CreateMemberAsync(client, "Team Member One");

        HttpResponseMessage response = await SetMembersAsync(client, teamId, memberId);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(response)).GetProperty("memberCount").GetInt32().ShouldBe(1);
        JsonElement member = await client.GetFromJsonAsync<JsonElement>(Route($"{MembersRoute}/{memberId}"), Cancellation);
        member.GetProperty("teamId").GetString().ShouldBe(teamId);
        member.GetProperty("teamName").GetString().ShouldBe(team.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Setting_an_unknown_member_returns_400_and_changes_nothing()
    {
        using HttpClient client = factory.CreateClient();
        string teamId = (await CreateTeamAsync(client, UniqueName("Infra"))).GetProperty("id").GetString().ShouldNotBeNull();

        HttpResponseMessage response = await SetMembersAsync(client, teamId, Guid.NewGuid().ToString());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonElement teams = await client.GetFromJsonAsync<JsonElement>(Route(TeamsRoute), Cancellation);
        teams.EnumerateArray().Single(team => team.GetProperty("id").GetString() == teamId).GetProperty("memberCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task A_member_can_be_added_to_a_team_and_an_unknown_team_returns_400()
    {
        using HttpClient client = factory.CreateClient();
        string teamId = (await CreateTeamAsync(client, UniqueName("QA"))).GetProperty("id").GetString().ShouldNotBeNull();

        string memberId = await CreateMemberAsync(client, "Team Member Two", teamId);
        HttpResponseMessage unknown = await client.PostAsJsonAsync(
            Route(MembersRoute),
            new { name = "Team Member Three", weeklyCapacityHours = (decimal?)null, teamId = Guid.NewGuid(), skills = new[] { new { name = "C#", proficiency = 4 } } },
            Cancellation);

        memberId.ShouldNotBeNullOrEmpty();
        unknown.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Deleting_a_team_returns_204_and_keeps_its_members_with_no_team()
    {
        using HttpClient client = factory.CreateClient();
        string teamId = (await CreateTeamAsync(client, UniqueName("Temp"))).GetProperty("id").GetString().ShouldNotBeNull();
        string memberId = await CreateMemberAsync(client, "Team Member Four", teamId);

        HttpResponseMessage response = await client.DeleteAsync(Route($"{TeamsRoute}/{teamId}"), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        JsonElement member = await client.GetFromJsonAsync<JsonElement>(Route($"{MembersRoute}/{memberId}"), Cancellation);
        member.GetProperty("teamId").ValueKind.ShouldBe(JsonValueKind.Null);
    }
}
