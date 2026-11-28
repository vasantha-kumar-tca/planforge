using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute.ExceptionExtensions;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.SkillAliases;
using static ReqMapper.Api.IntegrationTests.SkillAliases.SkillAliasApiCalls;

namespace ReqMapper.Api.IntegrationTests.SkillAliases;

/// <summary>
/// The suggest, confirm, reject and edit flow with a fake <see cref="ISkillAliasSuggester"/>, so no model
/// is called. The fake proposes one group made of skills the test just put in the pool.
/// </summary>
public sealed class SkillAliasSuggestionEndpointsTests(ReqMapperApiFactory factory) : IClassFixture<ReqMapperApiFactory>
{
    private static WebApplicationFactory<Program> WithSuggester(
        ReqMapperApiFactory factory, ISkillAliasSuggester suggester) =>
        factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddScoped(_ => suggester)));

    private static ISkillAliasSuggester Proposing(string canonicalName, params string[] aliasNames)
    {
        ISkillAliasSuggester suggester = Substitute.For<ISkillAliasSuggester>();
        suggester.SuggestAsync(Arg.Any<AliasSuggestionRequest>(), Arg.Any<CancellationToken>())
            .Returns(new AliasSuggestions(
                AliasSuggestionOutcome.Completed, [new ProposedAliasGroup(canonicalName, aliasNames)], 0, SubmittedSkillCount: 3));
        return suggester;
    }

    private static ISkillAliasSuggester Failing(AliasSuggestionOutcome outcome)
    {
        ISkillAliasSuggester suggester = Substitute.For<ISkillAliasSuggester>();
        suggester.SuggestAsync(Arg.Any<AliasSuggestionRequest>(), Arg.Any<CancellationToken>())
            .Returns(new AliasSuggestions(outcome, [], 0, SubmittedSkillCount: 3));
        return suggester;
    }

    private static async Task<(string Id, string Main, string First, string Second)> SuggestThreeSkillsAsync(
        ReqMapperApiFactory factory, HttpClient poolClient)
    {
        string main = UniqueSkill(".NET");
        string first = UniqueSkill("C#");
        string second = UniqueSkill("ASP.NET");
        await AddMemberWithSkillAsync(poolClient, main);
        await AddMemberWithSkillAsync(poolClient, first);
        await AddMemberWithSkillAsync(poolClient, second);

        await using WebApplicationFactory<Program> host = WithSuggester(factory, Proposing(main, first, second));
        using HttpClient client = host.CreateClient();
        JsonElement response = await PostOkAsync(client, GroupsRoute + "/suggestions");

        string id = response.GetProperty("createdGroups")[0].GetProperty("id").GetString()!;
        return (id, main, first, second);
    }

    [Fact]
    public async Task Suggesting_stores_Suggested_groups_and_leaves_the_counts_unchanged()
    {
        using HttpClient client = factory.CreateClient();
        string main = UniqueSkill(".NET");
        string first = UniqueSkill("C#");
        string second = UniqueSkill("ASP.NET");
        await AddMemberWithSkillAsync(client, main);
        await AddMemberWithSkillAsync(client, first);
        await AddMemberWithSkillAsync(client, second);
        ISkillAliasSuggester suggester = Proposing(main, first, second);
        await using WebApplicationFactory<Program> host = WithSuggester(factory, suggester);
        using HttpClient suggestingClient = host.CreateClient();

        HttpResponseMessage response = await PostAsync(suggestingClient, GroupsRoute + "/suggestions");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonElement body = await ReadAsync(response);
        JsonElement created = body.GetProperty("createdGroups").EnumerateArray().Single();
        created.GetProperty("status").GetString().ShouldBe("Suggested");
        created.GetProperty("canonicalName").GetString().ShouldBe(main);
        Strings(created.GetProperty("aliases")).ShouldBe([first, second]);
        body.GetProperty("consideredSkillCount").GetInt32().ShouldBe(3);
        body.GetProperty("discardedGroupCount").GetInt32().ShouldBe(0);
        (await HolderCountAsync(client, main)).ShouldBe(1);
        (await HolderCountAsync(client, first)).ShouldBe(1);
        await suggester.Received(1).SuggestAsync(
            Arg.Is<AliasSuggestionRequest>(request => request.SkillNames.Contains(first)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Confirming_a_suggestion_merges_the_holders_into_one_row()
    {
        using HttpClient client = factory.CreateClient();
        (string id, string main, string first, _) = await SuggestThreeSkillsAsync(factory, client);

        JsonElement confirmed = await PostOkAsync(client, $"{GroupsRoute}/{id}/confirm");

        confirmed.GetProperty("status").GetString().ShouldBe("Confirmed");
        (await HolderCountAsync(client, main)).ShouldBe(3);
        (await HasSkillRowAsync(client, first)).ShouldBeFalse();
    }

    [Fact]
    public async Task Rejecting_a_suggestion_keeps_the_counts_and_the_group_listed_as_Rejected()
    {
        using HttpClient client = factory.CreateClient();
        (string id, string main, _, _) = await SuggestThreeSkillsAsync(factory, client);

        JsonElement rejected = await PostOkAsync(client, $"{GroupsRoute}/{id}/reject");

        rejected.GetProperty("status").GetString().ShouldBe("Rejected");
        (await HolderCountAsync(client, main)).ShouldBe(1);
    }

    [Fact]
    public async Task An_edited_suggestion_keeps_its_edited_members_when_confirmed()
    {
        using HttpClient client = factory.CreateClient();
        (string id, string main, string first, string second) = await SuggestThreeSkillsAsync(factory, client);

        HttpResponseMessage edit = await client.PutAsJsonAsync(
            Route($"{GroupsRoute}/{id}"), GroupBody(main, first), Cancellation);

        edit.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(edit)).GetProperty("status").GetString().ShouldBe("Suggested");
        JsonElement confirmed = await PostOkAsync(client, $"{GroupsRoute}/{id}/confirm");
        Strings(confirmed.GetProperty("aliases")).ShouldBe([first]);
        (await HolderCountAsync(client, main)).ShouldBe(2);
        (await HolderCountAsync(client, second)).ShouldBe(1);
    }

    [Fact]
    public async Task Confirming_a_suggestion_that_now_overlaps_a_confirmed_group_is_a_409_with_the_exact_message()
    {
        using HttpClient client = factory.CreateClient();
        (string id, _, string first, _) = await SuggestThreeSkillsAsync(factory, client);
        string otherGroup = UniqueSkill("Other");
        await CreateGroupAsync(client, otherGroup, first);

        HttpResponseMessage response = await PostAsync(client, $"{GroupsRoute}/{id}/confirm");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonElement problem = await ReadAsync(response);
        problem.GetProperty("code").GetString().ShouldBe("SkillAliases.SkillAlreadyInConfirmedGroup");
        problem.GetProperty("detail").GetString().ShouldBe($"'{first}' is already in the confirmed group '{otherGroup}'.");
    }

    [Fact]
    public async Task Only_a_suggested_group_can_be_confirmed_or_rejected()
    {
        using HttpClient client = factory.CreateClient();
        (string id, _, _, _) = await SuggestThreeSkillsAsync(factory, client);
        await PostOkAsync(client, $"{GroupsRoute}/{id}/confirm");

        HttpResponseMessage confirmAgain = await PostAsync(client, $"{GroupsRoute}/{id}/confirm");
        HttpResponseMessage rejectConfirmed = await PostAsync(client, $"{GroupsRoute}/{id}/reject");

        foreach (HttpResponseMessage response in new[] { confirmAgain, rejectConfirmed })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            JsonElement problem = await ReadAsync(response);
            problem.GetProperty("code").GetString().ShouldBe("SkillAliases.NotSuggested");
            problem.GetProperty("detail").GetString().ShouldBe("Only a suggested group can be confirmed or rejected.");
        }
    }

    [Fact]
    public async Task A_rejected_group_cannot_be_edited()
    {
        using HttpClient client = factory.CreateClient();
        (string id, string main, string first, _) = await SuggestThreeSkillsAsync(factory, client);
        await PostOkAsync(client, $"{GroupsRoute}/{id}/reject");

        HttpResponseMessage response = await client.PutAsJsonAsync(
            Route($"{GroupsRoute}/{id}"), GroupBody(main, first), Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonElement problem = await ReadAsync(response);
        problem.GetProperty("code").GetString().ShouldBe("SkillAliases.RejectedGroupNotEditable");
        problem.GetProperty("detail").GetString().ShouldBe("A rejected group cannot be edited.");
    }

    [Theory]
    [InlineData(AliasSuggestionOutcome.LlmUnavailable, "SkillAliases.LlmUnavailable", "The AI model did not respond. Try again later.")]
    [InlineData(AliasSuggestionOutcome.InvalidModelResponse, "SkillAliases.InvalidModelResponse", "The AI model gave an answer that could not be used. Try again.")]
    public async Task A_failed_suggestion_run_is_a_503_with_the_code_of_the_failure(
        AliasSuggestionOutcome outcome, string code, string detail)
    {
        using HttpClient poolClient = factory.CreateClient();
        await AddMemberWithSkillAsync(poolClient, UniqueSkill("Alpha"));
        await AddMemberWithSkillAsync(poolClient, UniqueSkill("Beta"));
        await using WebApplicationFactory<Program> host = WithSuggester(factory, Failing(outcome));
        using HttpClient client = host.CreateClient();

        HttpResponseMessage response = await PostAsync(client, GroupsRoute + "/suggestions");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        JsonElement problem = await ReadAsync(response);
        problem.GetProperty("code").GetString().ShouldBe(code);
        problem.GetProperty("detail").GetString().ShouldBe(detail);
    }

    [Fact]
    public async Task A_model_that_times_out_is_a_503_LlmUnavailable_and_not_a_500()
    {
        using HttpClient poolClient = factory.CreateClient();
        await AddMemberWithSkillAsync(poolClient, UniqueSkill("Alpha"));
        await AddMemberWithSkillAsync(poolClient, UniqueSkill("Beta"));
        IChatClient timingOut = Substitute.For<IChatClient>();
        timingOut.GetResponseAsync(
                Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new TaskCanceledException("The request timed out."));
        await using WebApplicationFactory<Program> host = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddKeyedSingleton<IChatClient>(AgentNames.SkillAliasSuggester, timingOut)));
        using HttpClient client = host.CreateClient();

        HttpResponseMessage response = await PostAsync(client, GroupsRoute + "/suggestions");

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        JsonElement problem = await ReadAsync(response);
        problem.GetProperty("code").GetString().ShouldBe("SkillAliases.LlmUnavailable");
    }
}
