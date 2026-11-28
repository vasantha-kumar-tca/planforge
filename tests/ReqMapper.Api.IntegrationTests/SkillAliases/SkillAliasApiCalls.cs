using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ReqMapper.Api.IntegrationTests.SkillAliases;

/// <summary>
/// The HTTP calls the skill alias tests share. All tests of a class share one database, so every test
/// invents skill names nobody else uses and asserts on those rows only.
/// </summary>
internal static class SkillAliasApiCalls
{
    public const string PoolRoute = "/api/resource-pool";
    public const string GroupsRoute = PoolRoute + "/skill-alias-groups";

    private const int ProficientLevel = 4;

    public static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static Uri Route(string path) => new(path, UriKind.Relative);

    public static string UniqueSkill(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..(prefix.Length + 9)];

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

    public static async Task AddMemberWithSkillAsync(HttpClient client, string skillName)
    {
        var member = new
        {
            name = $"Member {Guid.NewGuid():N}",
            weeklyCapacityHours = 40,
            skills = new[] { new { name = skillName, proficiency = ProficientLevel } },
        };

        HttpResponseMessage response = await client.PostAsJsonAsync(Route(PoolRoute + "/members"), member, Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    public static object GroupBody(string canonicalName, params string[] aliases) => new { canonicalName, aliases };

    public static async Task<JsonElement> CreateGroupAsync(HttpClient client, string canonicalName, params string[] aliases)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(
            Route(GroupsRoute), GroupBody(canonicalName, aliases), Cancellation);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await ReadAsync(response);
    }

    public static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path) =>
        await client.PostAsync(Route(path), content: null, Cancellation);

    public static async Task<JsonElement> PostOkAsync(HttpClient client, string path)
    {
        HttpResponseMessage response = await PostAsync(client, path);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await ReadAsync(response);
    }

    /// <summary>The skills panel row with this name, or a failed assertion when there is none.</summary>
    public static async Task<JsonElement> SkillRowAsync(HttpClient client, string name)
    {
        JsonElement skills = (await client.GetFromJsonAsync<JsonElement>(Route(PoolRoute + "/skills"), Cancellation))
            .GetProperty("skills");

        return skills.EnumerateArray().Single(row => row.GetProperty("name").GetString() == name);
    }

    public static async Task<bool> HasSkillRowAsync(HttpClient client, string name)
    {
        JsonElement skills = (await client.GetFromJsonAsync<JsonElement>(Route(PoolRoute + "/skills"), Cancellation))
            .GetProperty("skills");

        return skills.EnumerateArray().Any(row => row.GetProperty("name").GetString() == name);
    }

    public static async Task<int> HolderCountAsync(HttpClient client, string name) =>
        (await SkillRowAsync(client, name)).GetProperty("holderCount").GetInt32();

    public static string[] Strings(JsonElement array) =>
        [.. array.EnumerateArray().Select(item => item.GetString()!)];
}
