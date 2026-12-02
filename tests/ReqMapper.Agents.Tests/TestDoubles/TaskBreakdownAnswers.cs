namespace ReqMapper.Agents.Tests.TestDoubles;

/// <summary>Canned Task Decomposer answers for the workflow tests. They fit the default architect blueprint (Hosting, Azure).</summary>
internal static class TaskBreakdownAnswers
{
    /// <summary>Two tasks, the second after the first, both for the Azure skill.</summary>
    public const string Valid =
        """
        {"tasks":[
          {"taskKey":"infra","title":"Provision the hosting","layer":"Hosting","skillName":"Azure","minimumProficiency":2,"estimatedHours":16,"dependsOn":[]},
          {"taskKey":"deploy","title":"Set up the deployment","layer":"Hosting","skillName":"azure","minimumProficiency":3,"estimatedHours":24.5,"dependsOn":["infra"]}
        ]}
        """;

    /// <summary>A task that names a skill nobody could hold, which the verifier rejects.</summary>
    public const string UnknownSkill =
        """{"tasks":[{"taskKey":"a","title":"Do it","layer":"Hosting","skillName":"Cobol","minimumProficiency":2,"estimatedHours":8,"dependsOn":[]}]}""";

    /// <summary>A task whose dependency list holds a null, which schema validation lets through and the verifier rejects.</summary>
    public const string NullDependency =
        """{"tasks":[{"taskKey":"a","title":"Do it","layer":"Hosting","skillName":"Azure","minimumProficiency":2,"estimatedHours":8,"dependsOn":[null]}]}""";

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

        return "{\"tasks\":[{" + string.Join(",", fields.Select(pair => $"\"{pair.Key}\":{pair.Value}")) + "}]}";
    }

    /// <summary>Two tasks that wait for each other, which the verifier rejects.</summary>
    public const string Cycle =
        """
        {"tasks":[
          {"taskKey":"a","title":"A","layer":"Hosting","skillName":"Azure","minimumProficiency":2,"estimatedHours":8,"dependsOn":["b"]},
          {"taskKey":"b","title":"B","layer":"Hosting","skillName":"Azure","minimumProficiency":2,"estimatedHours":8,"dependsOn":["a"]}
        ]}
        """;
}
