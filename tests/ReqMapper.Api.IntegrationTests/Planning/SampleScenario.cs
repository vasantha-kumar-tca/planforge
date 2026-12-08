namespace ReqMapper.Api.IntegrationTests.Planning;

/// <summary>
/// What a fake model says about one sample document: the technologies its analyst reports as Mandated, each with the sentence
/// it quotes, and the task tree its decomposer answers with. The mandates and tasks are written by hand to match the sample.
/// </summary>
internal sealed record SampleScenario(IReadOnlyList<ScenarioMandate> Mandates, string DecomposerAnswer)
{
    private const string HarbourviewHosting = "All services are hosted in the customer's existing Azure tenant and integrate with their Entra ID.";
    private const string NorthmerePlatform = "The portal must be built with .NET and Angular, store data in PostgreSQL and run on the council's Azure tenant.";

    /// <summary>The 3-page library spec: the implicit Azure mandate on page 2, so the blueprint and both tasks are Azure.</summary>
    public static SampleScenario Harbourview { get; } = new(
        [new("Azure", HarbourviewHosting)],
        Tree(
            Task("hosting", "Host the services in the customer's Azure tenant", "Azure", 3, 16),
            Task("identity", "Sign members in with Entra ID", "Azure", 3, 24)));

    /// <summary>The 151-page council portal: one platform sentence on page 6 that mandates four technologies.</summary>
    public static SampleScenario Northmere { get; } = new(
        [new(".NET", NorthmerePlatform), new("Angular", NorthmerePlatform), new("PostgreSQL", NorthmerePlatform), new("Azure", NorthmerePlatform)],
        Tree(
            Task("api", "Case and account services", ".NET", 3, 40),
            Task("web", "Resident-facing pages", "Angular", 4, 40),
            Task("data", "Case database", "PostgreSQL", 3, 24),
            Task("cloud", "Provision the council's tenant", "Azure", 3, 16)));

    /// <summary>The payments spec: a Go ledger nobody can build, a Kafka stream one person can, and an Angular back office.</summary>
    public static SampleScenario Ledgerline { get; } = new(
        [
            new("Go", "The payment ledger is written in Go."),
            new("Kafka", "Payment events are published to a Kafka event stream so that other systems react without polling the ledger."),
            new("Angular", "The back office is an Angular application used by the operations team."),
        ],
        Tree(
            Task("ledger", "Build the payment ledger", "Go", 3, 40),
            Task("events", "Publish payment events", "Kafka", 3, 24),
            Task("backoffice", "Back-office screens", "Angular", 4, 32)));

    /// <summary>A task in the layer of its technology: the fake architect names each layer after the technology it chooses.</summary>
    private static string Task(string key, string title, string skill, int proficiency, int hours) =>
        $$"""{"taskKey":"{{key}}","title":"{{title}}","layer":"{{skill}}","skillName":"{{skill}}","minimumProficiency":{{proficiency}},"estimatedHours":{{hours}},"dependsOn":[]}""";

    private static string Tree(params string[] tasks) =>
        $$"""{"epics":[{"epicKey":"delivery","title":"Delivery","description":null,"stories":[{"storyKey":"build","title":"Build","description":null,"tasks":[{{string.Join(',', tasks)}}]}]}]}""";
}

/// <summary>A technology the fake analyst reports as Mandated, and the exact sentence of the document it quotes.</summary>
internal sealed record ScenarioMandate(string Technology, string Sentence);
