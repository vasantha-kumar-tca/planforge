namespace PlanForge.ArchitectureTests;

/// <summary>
/// ADR 0012 and ADR 0026: the owner query filter protects every owned table, so ignoring it is
/// allowed in the recovery-query files and the migrations only.
/// </summary>
public sealed class QueryFilterTests
{
    private const string IgnoreCall = "IgnoreQueryFilters";
    private static readonly string[] _recoveryQueriesFiles = ["IngestionRecoveryQueries.cs", "PlanningRecoveryQueries.cs"];
    private static readonly string _migrationsFolder = Path.Combine("Persistence", "Migrations") + Path.DirectorySeparatorChar;

    [Fact]
    public void Only_the_recovery_queries_and_the_migrations_ignore_the_owner_filter()
    {
        string sourceFolder = Path.Combine(FindRepositoryRoot(), "src");

        string[] offenders =
        [
            .. Directory.EnumerateFiles(sourceFolder, "*.cs", SearchOption.AllDirectories)
                .Where(path => !IsBuildOutput(path))
                .Where(path => File.ReadAllText(path).Contains(IgnoreCall, StringComparison.Ordinal))
                .Where(path => !IsAllowed(path))
                .Select(path => Path.GetRelativePath(sourceFolder, path)),
        ];

        offenders.ShouldBeEmpty(
            $"{IgnoreCall} may only appear in {string.Join(", ", _recoveryQueriesFiles)} and in {_migrationsFolder} (ADR 0026). Found in: {string.Join(", ", offenders)}");
    }

    [Fact]
    public void The_recovery_queries_really_use_the_exception_they_are_allowed()
    {
        string sourceFolder = Path.Combine(FindRepositoryRoot(), "src");

        string[] users =
        [
            .. Directory.EnumerateFiles(sourceFolder, "*.cs", SearchOption.AllDirectories)
                .Where(path => !IsBuildOutput(path))
                .Where(path => _recoveryQueriesFiles.Contains(Path.GetFileName(path)))
                .Where(path => File.ReadAllText(path).Contains(IgnoreCall, StringComparison.Ordinal))
                .Select(path => Path.GetFileName(path)),
        ];

        users.ShouldBe(
            _recoveryQueriesFiles,
            ignoreOrder: true,
            "every allow-listed file must use the exception; if one no longer needs it, remove it from the list (ADR 0026).");
    }

    private static bool IsAllowed(string path) =>
        _recoveryQueriesFiles.Contains(Path.GetFileName(path))
        || path.Contains(_migrationsFolder, StringComparison.Ordinal);

    private static bool IsBuildOutput(string path) =>
        path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
        || path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal);

    private static string FindRepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "PlanForge.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("PlanForge.slnx was not found above the test output folder.");
    }
}
