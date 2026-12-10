using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace ReqMapper.Api.IntegrationTests.ResourcePool;

/// <summary>
/// All tests share one database, so each one creates the members it needs and asserts on those
/// (or on counts before and after), never on the whole list.
/// </summary>
public sealed class TeamMemberEndpointsTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private const string MembersRoute = "/api/resource-pool/members";
    private static readonly string[] _sampleNames =
    [
        "Rahul Mehta", "Sofia Rossi", "Daniel Okafor", "Mei Lin", "Lukas Weber",
        "Aisha Khan", "Tomás García", "Priya Nair", "Emma Johansson", "Arjun Rao",
    ];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static Uri Route(string path) => new(path, UriKind.Relative);

    private static object Member(string name, decimal? hours = null, params object[] skills) => new
    {
        name,
        weeklyCapacityHours = hours,
        skills = skills.Length > 0 ? skills : [Skill("C#", 4)],
    };

    private static object Skill(string name, int proficiency, int? yearsOfExperience = null) =>
        new { name, proficiency, yearsOfExperience };

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

    private static async Task<JsonElement> ListAsync(HttpClient client) =>
        await client.GetFromJsonAsync<JsonElement>(Route(MembersRoute), Cancellation);

    private static async Task<JsonElement> AddValidAsync(HttpClient client, string name)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(Route(MembersRoute), Member(name), Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await ReadAsync(response);
    }

    private static string[] ErrorsAt(JsonElement problem, string key) =>
        [.. problem.GetProperty("errors").GetProperty(key).EnumerateArray().Select(message => message.GetString()!)];

    private static bool ContainsId(JsonElement members, string id) =>
        members.EnumerateArray().Any(member => member.GetProperty("id").GetString() == id);

    [Fact]
    public async Task A_new_database_lists_the_sample_team()
    {
        using HttpClient client = factory.CreateClient();

        JsonElement members = await ListAsync(client);

        string[] names = [.. members.EnumerateArray().Select(member => member.GetProperty("name").GetString()!)];
        _sampleNames.ShouldBeSubsetOf(names);
    }

    [Fact]
    public async Task Adding_a_member_without_capacity_uses_the_default_and_lists_the_member()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(MembersRoute), Member("Default Hours Person"), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        JsonElement created = await ReadAsync(response);
        string id = created.GetProperty("id").GetString()!;
        response.Headers.Location!.OriginalString.ShouldBe($"{MembersRoute}/{id}");
        created.GetProperty("weeklyCapacityHours").GetDecimal().ShouldBe(40m);
        ContainsId(await ListAsync(client), id).ShouldBeTrue();
    }

    [Fact]
    public async Task Updating_a_member_is_visible_from_a_new_client()
    {
        using HttpClient client = factory.CreateClient();
        string id = (await AddValidAsync(client, "Before Update")).GetProperty("id").GetString()!;

        HttpResponseMessage update = await client.PutAsJsonAsync(
            Route($"{MembersRoute}/{id}"),
            Member("After Update", 32m, Skill("Go", 3), Skill("Rust", 2)),
            Cancellation);

        update.StatusCode.ShouldBe(HttpStatusCode.OK);
        using HttpClient otherClient = factory.CreateClient();
        JsonElement loaded = await otherClient.GetFromJsonAsync<JsonElement>(Route($"{MembersRoute}/{id}"), Cancellation);
        loaded.GetProperty("name").GetString().ShouldBe("After Update");
        loaded.GetProperty("weeklyCapacityHours").GetDecimal().ShouldBe(32m);
        loaded.GetProperty("skills").EnumerateArray().Select(skill => skill.GetProperty("name").GetString())
            .ShouldBe(["Go", "Rust"]);
    }

    [Fact]
    public async Task Adding_a_member_with_years_returns_and_lists_them()
    {
        using HttpClient client = factory.CreateClient();
        var request = new { name = "Years Person", skills = new[] { Skill(".NET", 4, 5), Skill("SQL", 3) }, yearsOfExperience = 8 };

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(MembersRoute), request, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        JsonElement created = await ReadAsync(response);
        created.GetProperty("yearsOfExperience").GetInt32().ShouldBe(8);
        JsonElement[] skills = [.. created.GetProperty("skills").EnumerateArray()];
        skills[0].GetProperty("yearsOfExperience").GetInt32().ShouldBe(5);
        skills[1].GetProperty("yearsOfExperience").ValueKind.ShouldBe(JsonValueKind.Null);
        JsonElement loaded = await client.GetFromJsonAsync<JsonElement>(
            Route($"{MembersRoute}/{created.GetProperty("id").GetString()}"), Cancellation);
        loaded.GetProperty("yearsOfExperience").GetInt32().ShouldBe(8);
    }

    [Fact]
    public async Task A_body_without_the_years_fields_is_accepted_and_returns_null_years()
    {
        using HttpClient client = factory.CreateClient();

        JsonElement created = await AddValidAsync(client, "No Years Person");

        created.GetProperty("yearsOfExperience").ValueKind.ShouldBe(JsonValueKind.Null);
        created.GetProperty("skills")[0].GetProperty("yearsOfExperience").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(51)]
    public async Task Total_years_outside_the_range_are_rejected_under_the_years_key(int years)
    {
        using HttpClient client = factory.CreateClient();
        var request = new { name = "Out Of Range Years", skills = new[] { Skill("C#", 4) }, yearsOfExperience = years };

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(MembersRoute), request, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorsAt(await ReadAsync(response), "yearsOfExperience")
            .ShouldBe(["Years of experience must be a whole number from 0 to 50."]);
    }

    [Fact]
    public async Task Skill_years_above_the_total_are_rejected_on_the_skill_row()
    {
        using HttpClient client = factory.CreateClient();
        var request = new { name = "Too Senior Skill", skills = new[] { Skill(".NET", 4, 9) }, yearsOfExperience = 8 };

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(MembersRoute), request, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorsAt(await ReadAsync(response), "skills[0].yearsOfExperience")
            .ShouldBe(["Years in this skill cannot be more than the member's total years of experience (8)."]);
    }

    [Fact]
    public async Task Updating_a_member_without_years_clears_them()
    {
        using HttpClient client = factory.CreateClient();
        var create = new { name = "Clear Years", skills = new[] { Skill("C#", 4, 3) }, yearsOfExperience = 8 };
        string id = (await ReadAsync(await client.PostAsJsonAsync(Route(MembersRoute), create, Cancellation)))
            .GetProperty("id").GetString()!;

        HttpResponseMessage update = await client.PutAsJsonAsync(
            Route($"{MembersRoute}/{id}"), Member("Clear Years", 40m), Cancellation);

        update.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(update)).GetProperty("yearsOfExperience").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(61)]
    public async Task Capacity_outside_the_range_is_rejected_and_the_list_is_unchanged(int hours)
    {
        using HttpClient client = factory.CreateClient();
        int before = (await ListAsync(client)).GetArrayLength();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(MembersRoute), Member("Out Of Range", hours), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorsAt(await ReadAsync(response), "weeklyCapacityHours")
            .ShouldBe(["Weekly capacity must be more than 0 and at most 60 hours."]);
        (await ListAsync(client)).GetArrayLength().ShouldBe(before);
    }

    [Fact]
    public async Task Empty_name_and_no_skills_are_reported_together_under_camel_case_keys()
    {
        using HttpClient client = factory.CreateClient();
        var request = new { name = " ", weeklyCapacityHours = 40, skills = Array.Empty<object>() };

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(MembersRoute), request, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonElement problem = await ReadAsync(response);
        ErrorsAt(problem, "name").ShouldBe(["Enter a name."]);
        ErrorsAt(problem, "skills").ShouldBe(["Add at least one skill."]);
    }

    [Fact]
    public async Task A_proficiency_above_the_scale_is_rejected_on_its_skill_row()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(MembersRoute), Member("Bad Proficiency", 40m, Skill("C#", 6)), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorsAt(await ReadAsync(response), "skills[0].proficiency").ShouldBe(["Proficiency must be from 1 to 5."]);
    }

    [Fact]
    public async Task A_missing_skills_list_is_a_validation_error_not_a_server_error()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(MembersRoute), new { name = "No Skills Property" }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorsAt(await ReadAsync(response), "skills").ShouldBe(["Add at least one skill."]);
    }

    [Fact]
    public async Task The_same_skill_written_twice_is_rejected_on_the_later_row()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(MembersRoute), Member("Duplicate Skill", 40m, Skill("C#", 4), Skill(" c# ", 3)), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorsAt(await ReadAsync(response), "skills[1].name").ShouldBe(["'c#' is the same skill as 'C#'."]);
    }

    [Fact]
    public async Task Deleting_a_member_removes_it_and_a_second_delete_is_not_found()
    {
        using HttpClient client = factory.CreateClient();
        string id = (await AddValidAsync(client, "To Delete")).GetProperty("id").GetString()!;

        HttpResponseMessage deleted = await client.DeleteAsync(Route($"{MembersRoute}/{id}"), Cancellation);
        HttpResponseMessage getAfter = await client.GetAsync(Route($"{MembersRoute}/{id}"), Cancellation);
        HttpResponseMessage deleteAgain = await client.DeleteAsync(Route($"{MembersRoute}/{id}"), Cancellation);

        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        getAfter.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        deleteAgain.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        ContainsId(await ListAsync(client), id).ShouldBeFalse();
    }

    [Fact]
    public async Task An_unknown_id_is_a_not_found_problem_for_get_put_and_delete()
    {
        using HttpClient client = factory.CreateClient();
        Uri unknown = Route($"{MembersRoute}/{Guid.NewGuid()}");

        HttpResponseMessage get = await client.GetAsync(unknown, Cancellation);
        HttpResponseMessage put = await client.PutAsJsonAsync(unknown, Member("Nobody", 40m), Cancellation);
        HttpResponseMessage delete = await client.DeleteAsync(unknown, Cancellation);

        foreach (HttpResponseMessage response in new[] { get, put, delete })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
            (await ReadAsync(response)).GetProperty("status").GetInt32().ShouldBe(404);
        }
    }

    [Fact]
    public async Task Malformed_json_is_a_bad_request_problem()
    {
        using HttpClient client = factory.CreateClient();
        using var body = new StringContent("{ not json", Encoding.UTF8, "application/json");

        HttpResponseMessage response = await client.PostAsync(Route(MembersRoute), body, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Theory]
    [InlineData("37.5")]
    [InlineData("37.25")]
    public async Task Fractional_hours_with_at_most_two_decimals_are_stored_and_returned_unchanged(string hours)
    {
        using HttpClient client = factory.CreateClient();
        decimal expected = decimal.Parse(hours, System.Globalization.CultureInfo.InvariantCulture);

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(MembersRoute), Member("Fractional Hours", expected), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ReadAsync(response)).GetProperty("weeklyCapacityHours").GetDecimal().ShouldBe(expected);
    }

    [Fact]
    public async Task Two_members_can_share_a_name()
    {
        using HttpClient client = factory.CreateClient();

        await AddValidAsync(client, "Same Name");
        await AddValidAsync(client, "Same Name");

        (await ListAsync(client)).EnumerateArray()
            .Count(member => member.GetProperty("name").GetString() == "Same Name").ShouldBe(2);
    }

    [Fact]
    public async Task Too_many_decimals_are_rejected_and_nothing_is_saved()
    {
        using HttpClient client = factory.CreateClient();
        int before = (await ListAsync(client)).GetArrayLength();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(MembersRoute), Member("Too Precise", 37.125m), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorsAt(await ReadAsync(response), "weeklyCapacityHours")
            .ShouldBe(["Weekly capacity can have at most 2 decimal places."]);
        (await ListAsync(client)).GetArrayLength().ShouldBe(before);
    }

    [Fact]
    public async Task Hours_above_the_maximum_with_too_many_decimals_return_both_messages_range_first()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(MembersRoute), Member("Both Wrong", 60.125m), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorsAt(await ReadAsync(response), "weeklyCapacityHours").ShouldBe(
        [
            "Weekly capacity must be more than 0 and at most 60 hours.",
            "Weekly capacity can have at most 2 decimal places.",
        ]);
    }
}
