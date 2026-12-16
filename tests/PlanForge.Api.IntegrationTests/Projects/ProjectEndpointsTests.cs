using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Projects;
using PlanForge.Infrastructure.Persistence;
using static PlanForge.Api.IntegrationTests.Projects.ProjectApiCalls;

namespace PlanForge.Api.IntegrationTests.Projects;

/// <summary>
/// All tests share one database, so each one creates the projects it needs and asserts on those,
/// never on the whole list.
/// </summary>
public sealed class ProjectEndpointsTests(PlanForgeApiFactory factory) : IClassFixture<PlanForgeApiFactory>
{
    private static readonly DateTimeOffset _savedAt = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static string[] ErrorsAt(JsonElement problem, string key) =>
        [.. problem.GetProperty("errors").GetProperty(key).EnumerateArray().Select(message => message.GetString().ShouldNotBeNull())];

    private async Task<string> SeedProjectOfAnotherOwnerAsync()
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PlanForgeDbContext>();
        ProjectDetails details = ProjectDetails.Create("Another owner project", 10).Value;
        var project = Project.Create(new UserId(Guid.NewGuid()), details, _savedAt);

        database.Projects.Add(project);
        await database.SaveChangesAsync(Cancellation);

        return project.Id.Value.ToString();
    }

    [Fact]
    public async Task Creating_a_project_returns_201_with_a_location_and_no_documents()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(ProjectsRoute), new { name = "Payments revamp", durationWeeks = 12 }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        JsonElement project = await ReadAsync(response);
        string id = project.RequiredString("id");
        response.Headers.Location.ShouldNotBeNull().ToString().ShouldEndWith($"{ProjectsRoute}/{id}");
        project.GetProperty("name").GetString().ShouldBe("Payments revamp");
        project.GetProperty("durationWeeks").GetInt32().ShouldBe(12);
        project.GetProperty("documents").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task A_project_can_be_listed_opened_edited_and_deleted()
    {
        using HttpClient client = factory.CreateClient();
        string id = await CreateProjectAsync(client, "Crud project", 8);

        JsonElement list = await client.GetFromJsonAsync<JsonElement>(Route(ProjectsRoute), Cancellation);
        JsonElement listed = list.EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        listed.GetProperty("documentCount").GetInt32().ShouldBe(0);

        HttpResponseMessage edited = await client.PutAsJsonAsync(
            Route($"{ProjectsRoute}/{id}"), new { name = "Crud project renamed", durationWeeks = 20 }, Cancellation);
        edited.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonElement opened = await client.GetFromJsonAsync<JsonElement>(Route($"{ProjectsRoute}/{id}"), Cancellation);
        opened.GetProperty("name").GetString().ShouldBe("Crud project renamed");
        opened.GetProperty("durationWeeks").GetInt32().ShouldBe(20);

        HttpResponseMessage deleted = await client.DeleteAsync(Route($"{ProjectsRoute}/{id}"), Cancellation);
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync(Route($"{ProjectsRoute}/{id}"), Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Projects_are_listed_by_name()
    {
        using HttpClient client = factory.CreateClient();
        string prefix = $"Order {Guid.NewGuid():N}";
        await CreateProjectAsync(client, $"{prefix} b");
        await CreateProjectAsync(client, $"{prefix} a");

        JsonElement list = await client.GetFromJsonAsync<JsonElement>(Route(ProjectsRoute), Cancellation);

        list.EnumerateArray().Select(item => item.RequiredString("name"))
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
            .ShouldBe([$"{prefix} a", $"{prefix} b"]);
    }

    [Fact]
    public async Task A_project_without_a_name_or_duration_gets_a_message_for_each_field()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(ProjectsRoute), new { }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonElement problem = await ReadAsync(response);
        ErrorsAt(problem, "name").ShouldBe(["Enter a project name."]);
        ErrorsAt(problem, "durationWeeks").ShouldBe(["Enter the duration in whole weeks from 1 to 104."]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(105)]
    public async Task A_duration_outside_one_to_104_weeks_is_rejected(int weeks)
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(ProjectsRoute), new { name = "Out of range", durationWeeks = weeks }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorsAt(await ReadAsync(response), "durationWeeks").ShouldBe(["Enter the duration in whole weeks from 1 to 104."]);
    }

    [Fact]
    public async Task A_name_over_100_characters_is_rejected()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(ProjectsRoute), new { name = new string('n', 101), durationWeeks = 5 }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorsAt(await ReadAsync(response), "name").ShouldBe(["The project name can have at most 100 characters."]);
    }

    [Fact]
    public async Task Editing_with_invalid_values_returns_400_and_keeps_the_project()
    {
        using HttpClient client = factory.CreateClient();
        string id = await CreateProjectAsync(client, "Keep me", 6);

        HttpResponseMessage response = await client.PutAsJsonAsync(
            Route($"{ProjectsRoute}/{id}"), new { name = "", durationWeeks = 6 }, Cancellation);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonElement opened = await client.GetFromJsonAsync<JsonElement>(Route($"{ProjectsRoute}/{id}"), Cancellation);
        opened.GetProperty("name").GetString().ShouldBe("Keep me");
    }

    [Fact]
    public async Task An_unknown_project_gives_404_with_a_code_for_open_edit_and_delete()
    {
        using HttpClient client = factory.CreateClient();
        Uri route = Route($"{ProjectsRoute}/{Guid.NewGuid()}");

        HttpResponseMessage open = await client.GetAsync(route, Cancellation);
        HttpResponseMessage edit = await client.PutAsJsonAsync(route, new { name = "x", durationWeeks = 1 }, Cancellation);
        HttpResponseMessage delete = await client.DeleteAsync(route, Cancellation);

        foreach (HttpResponseMessage response in new[] { open, edit, delete })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            JsonElement problem = await ReadAsync(response);
            problem.GetProperty("code").GetString().ShouldBe("Projects.ProjectNotFound");
            problem.GetProperty("detail").GetString().ShouldBe("This project no longer exists.");
        }
    }

    [Fact]
    public async Task The_rules_report_the_limits_and_the_accepted_extensions()
    {
        using HttpClient client = factory.CreateClient();

        JsonElement rules = await client.GetFromJsonAsync<JsonElement>(Route($"{ProjectsRoute}/rules"), Cancellation);

        rules.GetProperty("maxNameLength").GetInt32().ShouldBe(100);
        rules.GetProperty("minDurationWeeks").GetInt32().ShouldBe(1);
        rules.GetProperty("maxDurationWeeks").GetInt32().ShouldBe(104);
        rules.GetProperty("maxFileBytes").GetInt64().ShouldBe(104_857_600);
        rules.GetProperty("maxChunksPerDocument").GetInt32().ShouldBe(500);
        rules.GetProperty("acceptedFileExtensions").EnumerateArray().Select(item => item.GetString())
            .ShouldBe([".txt", ".md", ".markdown", ".pdf", ".docx", ".pptx"], ignoreOrder: true);
    }

    [Fact]
    public async Task Another_owners_project_is_invisible_in_every_route()
    {
        using HttpClient client = factory.CreateClient();
        string foreignId = await SeedProjectOfAnotherOwnerAsync();
        Uri route = Route($"{ProjectsRoute}/{foreignId}");

        JsonElement list = await client.GetFromJsonAsync<JsonElement>(Route(ProjectsRoute), Cancellation);
        list.EnumerateArray().Any(item => item.GetProperty("id").GetString() == foreignId).ShouldBeFalse();
        (await client.GetAsync(route, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PutAsJsonAsync(route, new { name = "Mine now", durationWeeks = 3 }, Cancellation))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await UploadAsync(client, foreignId, "x.md", "# Hi"u8.ToArray())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.DeleteAsync(route, Cancellation)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
