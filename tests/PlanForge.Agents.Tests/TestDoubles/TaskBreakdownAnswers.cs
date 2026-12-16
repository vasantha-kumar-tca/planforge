namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>Canned Task Decomposer answers for the workflow tests. They fit the default architect blueprint (Hosting, Azure).</summary>
internal static class TaskBreakdownAnswers
{
    private const string InfraTask =
        """{"taskKey":"infra","title":"Provision the hosting","layer":"Hosting","skillName":"Azure","minimumProficiency":2,"estimatedHours":16,"dependsOn":[]}""";

    private const string DeployTask =
        """{"taskKey":"deploy","title":"Set up the deployment","layer":"Hosting","skillName":"azure","minimumProficiency":3,"estimatedHours":24.5,"dependsOn":["infra"]}""";

    /// <summary>One epic with two stories of one task each; the second task waits for the first, across stories.</summary>
    public const string Valid =
        $$"""
        {"epics":[
          {"epicKey":"platform","title":"Platform","description":"Where the solution runs.","stories":[
            {"storyKey":"environment","title":"An environment","description":null,"tasks":[{{InfraTask}}]},
            {"storyKey":"release","title":"A release path","description":"Ship what is built.","tasks":[{{DeployTask}}]}
          ]}
        ]}
        """;

    /// <summary>A task that names a skill nobody could hold, which the verifier rejects.</summary>
    public static string UnknownSkill { get; } =
        Wrap("""{"taskKey":"a","title":"Do it","layer":"Hosting","skillName":"Cobol","minimumProficiency":2,"estimatedHours":8,"dependsOn":[]}""");

    /// <summary>A task whose dependency list holds a null, which schema validation lets through and the verifier rejects.</summary>
    public static string NullDependency { get; } =
        Wrap("""{"taskKey":"a","title":"Do it","layer":"Hosting","skillName":"Azure","minimumProficiency":2,"estimatedHours":8,"dependsOn":[null]}""");

    /// <summary>Two tasks that wait for each other, which the verifier rejects.</summary>
    public static string Cycle { get; } =
        Wrap(
            """{"taskKey":"a","title":"A","layer":"Hosting","skillName":"Azure","minimumProficiency":2,"estimatedHours":8,"dependsOn":["b"]}""",
            """{"taskKey":"b","title":"B","layer":"Hosting","skillName":"Azure","minimumProficiency":2,"estimatedHours":8,"dependsOn":["a"]}""");

    /// <summary>The same task in two stories and a third story with no task: two tree errors in one answer.</summary>
    public const string TaskInTwoStoriesAndAnEmptyStory =
        $$"""
        {"epics":[{"epicKey":"e","title":"E","description":null,"stories":[
          {"storyKey":"s1","title":"S1","description":null,"tasks":[{{InfraTask}}]},
          {"storyKey":"s2","title":"S2","description":null,"tasks":[{{InfraTask}}]},
          {"storyKey":"s3","title":"S3","description":null,"tasks":[]}
        ]}]}
        """;

    /// <summary>One valid task whose text field <paramref name="field"/> holds <paramref name="jsonValue"/> (for example <c>null</c> or <c>"  "</c>).</summary>
    public static string SingleTaskWith(string field, string jsonValue)
    {
        Dictionary<string, string> fields = new()
        {
            ["taskKey"] = "\"a\"",
            ["title"] = "\"Do it\"",
            ["layer"] = "\"Hosting\"",
            ["skillName"] = "\"Azure\"",
            ["minimumProficiency"] = "2",
            ["estimatedHours"] = "8",
            ["dependsOn"] = "[]",
            [field] = jsonValue,
        };

        return Wrap("{" + string.Join(",", fields.Select(pair => $"\"{pair.Key}\":{pair.Value}")) + "}");
    }

    /// <summary>One epic and one story that hold the given task objects.</summary>
    public static string Wrap(params string[] tasks) =>
        """{"epics":[{"epicKey":"e","title":"E","description":null,"stories":[{"storyKey":"s","title":"S","description":null,"tasks":[""" + string.Join(",", tasks) + "]}]}]}";
}
