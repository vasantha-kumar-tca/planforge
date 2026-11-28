using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static ReqMapper.Api.IntegrationTests.SkillAliases.SkillAliasApiCalls;

namespace ReqMapper.Api.IntegrationTests.SkillAliases;

/// <summary>
/// Groups made by hand, with no LLM configured (the test host has none): the counts, the edit and
/// delete rules, the problem bodies, and the 503 of "suggest aliases" without a model.
/// </summary>
public sealed class SkillAliasGroupEndpointsTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    [Fact]
    public async Task Confirming_a_group_by_hand_merges_the_holders_of_its_skills_into_one_row()
    {
        using HttpClient client = factory.CreateClient();
        string dotNet = UniqueSkill(".NET");
        string csharp = UniqueSkill("C#");
        string aspNet = UniqueSkill("ASP.NET");
        await AddMemberWithSkillAsync(client, dotNet);
        await AddMemberWithSkillAsync(client, csharp);
        await AddMemberWithSkillAsync(client, aspNet);
        (await HolderCountAsync(client, dotNet)).ShouldBe(1);

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(GroupsRoute), GroupBody(dotNet, csharp, aspNet), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        JsonElement group = await ReadAsync(response);
        string id = group.GetProperty("id").GetString()!;
        response.Headers.Location!.OriginalString.ShouldBe($"{GroupsRoute}/{id}");
        group.GetProperty("status").GetString().ShouldBe("Confirmed");
        JsonElement row = await SkillRowAsync(client, dotNet);
        row.GetProperty("holderCount").GetInt32().ShouldBe(3);
        row.GetProperty("aliasGroupId").GetString().ShouldBe(id);
        Strings(row.GetProperty("aliases")).ShouldBe([csharp, aspNet], ignoreOrder: true);
        (await HasSkillRowAsync(client, csharp)).ShouldBeFalse();
    }

    [Fact]
    public async Task An_ungrouped_skill_row_has_no_group_id_and_no_aliases()
    {
        using HttpClient client = factory.CreateClient();
        string skill = UniqueSkill("Solo");
        await AddMemberWithSkillAsync(client, skill);

        JsonElement row = await SkillRowAsync(client, skill);

        row.GetProperty("aliasGroupId").ValueKind.ShouldBe(JsonValueKind.Null);
        row.GetProperty("aliases").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task Creating_editing_and_deleting_a_confirmed_group_changes_the_counts_and_back()
    {
        using HttpClient client = factory.CreateClient();
        string main = UniqueSkill("Main");
        string first = UniqueSkill("First");
        string second = UniqueSkill("Second");
        await AddMemberWithSkillAsync(client, main);
        await AddMemberWithSkillAsync(client, first);
        await AddMemberWithSkillAsync(client, second);
        string id = (await CreateGroupAsync(client, main, first)).GetProperty("id").GetString()!;
        (await HolderCountAsync(client, main)).ShouldBe(2);

        HttpResponseMessage edit = await client.PutAsJsonAsync(
            Route($"{GroupsRoute}/{id}"), GroupBody(main, first, second), Cancellation);

        edit.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await HolderCountAsync(client, main)).ShouldBe(3);

        HttpResponseMessage delete = await client.DeleteAsync(Route($"{GroupsRoute}/{id}"), Cancellation);

        delete.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await HolderCountAsync(client, main)).ShouldBe(1);
        (await HolderCountAsync(client, first)).ShouldBe(1);
    }

    [Fact]
    public async Task The_group_list_shows_the_status_as_text()
    {
        using HttpClient client = factory.CreateClient();
        string id = (await CreateGroupAsync(client, UniqueSkill("Listed"), UniqueSkill("Alias")))
            .GetProperty("id").GetString()!;

        JsonElement groups = await client.GetFromJsonAsync<JsonElement>(Route(GroupsRoute), Cancellation);

        JsonElement listed = groups.EnumerateArray().Single(group => group.GetProperty("id").GetString() == id);
        listed.GetProperty("status").GetString().ShouldBe("Confirmed");
    }

    [Fact]
    public async Task Creating_a_group_with_a_skill_already_in_a_confirmed_group_is_a_409_naming_both()
    {
        using HttpClient client = factory.CreateClient();
        string dotNet = UniqueSkill(".NET");
        string csharp = UniqueSkill("C#");
        await CreateGroupAsync(client, dotNet, csharp);

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(GroupsRoute), GroupBody(UniqueSkill("Other"), csharp), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonElement problem = await ReadAsync(response);
        problem.GetProperty("code").GetString().ShouldBe("SkillAliases.SkillAlreadyInConfirmedGroup");
        problem.GetProperty("detail").GetString().ShouldBe($"'{csharp}' is already in the confirmed group '{dotNet}'.");
    }

    [Fact]
    public async Task Editing_a_group_into_another_confirmed_group_is_a_409()
    {
        using HttpClient client = factory.CreateClient();
        string taken = UniqueSkill("Taken");
        string takenGroup = UniqueSkill("TakenGroup");
        await CreateGroupAsync(client, takenGroup, taken);
        string id = (await CreateGroupAsync(client, UniqueSkill("Mine"), UniqueSkill("Alias")))
            .GetProperty("id").GetString()!;

        HttpResponseMessage response = await client.PutAsJsonAsync(
            Route($"{GroupsRoute}/{id}"), GroupBody(UniqueSkill("Mine"), taken), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonElement problem = await ReadAsync(response);
        problem.GetProperty("code").GetString().ShouldBe("SkillAliases.SkillAlreadyInConfirmedGroup");
        problem.GetProperty("detail").GetString().ShouldBe($"'{taken}' is already in the confirmed group '{takenGroup}'.");
    }

    [Fact]
    public async Task A_repeated_alias_is_rejected_on_its_own_row_and_nothing_is_created()
    {
        using HttpClient client = factory.CreateClient();
        string alias = UniqueSkill("Twice");

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(GroupsRoute), GroupBody(UniqueSkill("Name"), alias, alias), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonElement problem = await ReadAsync(response);
        problem.GetProperty("errors").GetProperty("aliases[1]").GetArrayLength().ShouldBe(1);
        problem.TryGetProperty("code", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task A_group_without_aliases_is_rejected_under_the_aliases_key()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(GroupsRoute), new { canonicalName = UniqueSkill("Name") }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonElement problem = await ReadAsync(response);
        Strings(problem.GetProperty("errors").GetProperty("aliases")).ShouldBe(["Add at least one alias."]);
    }

    [Fact]
    public async Task Editing_deleting_confirming_or_rejecting_an_unknown_group_is_a_404()
    {
        using HttpClient client = factory.CreateClient();
        string unknown = $"{GroupsRoute}/{Guid.NewGuid()}";

        HttpResponseMessage[] responses =
        [
            await client.PutAsJsonAsync(Route(unknown), GroupBody("Name", "Alias"), Cancellation),
            await client.DeleteAsync(Route(unknown), Cancellation),
            await PostAsync(client, $"{unknown}/confirm"),
            await PostAsync(client, $"{unknown}/reject"),
        ];

        foreach (HttpResponseMessage response in responses)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            JsonElement problem = await ReadAsync(response);
            problem.GetProperty("code").GetString().ShouldBe("SkillAliases.GroupNotFound");
            problem.GetProperty("detail").GetString().ShouldBe("This alias group no longer exists.");
        }
    }

    [Fact]
    public async Task Without_an_LLM_suggestions_are_a_503_with_a_code_and_manual_groups_still_work()
    {
        using HttpClient client = factory.CreateClient();
        await AddMemberWithSkillAsync(client, UniqueSkill("Alpha"));
        await AddMemberWithSkillAsync(client, UniqueSkill("Beta"));

        HttpResponseMessage suggest = await PostAsync(client, GroupsRoute + "/suggestions");

        suggest.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        JsonElement problem = await ReadAsync(suggest);
        problem.GetProperty("code").GetString().ShouldBe("SkillAliases.LlmNotConfigured");
        problem.GetProperty("detail").GetString().ShouldBe(
            "Suggestions need an AI model, and none is configured. You can still create groups by hand.");
        (await CreateGroupAsync(client, UniqueSkill("Manual"), UniqueSkill("Alias")))
            .GetProperty("status").GetString().ShouldBe("Confirmed");
    }
}
