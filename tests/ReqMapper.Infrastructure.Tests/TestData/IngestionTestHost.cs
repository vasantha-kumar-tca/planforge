using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ReqMapper.Application;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Models.Progress;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Ownership;
using ReqMapper.Domain.Projects;
using ReqMapper.Infrastructure.Documents;
using ReqMapper.Infrastructure.Persistence;

namespace ReqMapper.Infrastructure.Tests.TestData;

/// <summary>
/// The app's real ingestion wiring on a throwaway database and a temporary data folder, with no
/// hosted service started: tests start the worker or the recovery service themselves.
/// </summary>
internal sealed class IngestionTestHost : IAsyncDisposable
{
    private readonly string _contentRoot = Path.Combine(Path.GetTempPath(), $"reqmapper_ingestion_{Guid.NewGuid():N}");
    private readonly ServiceProvider _provider;
    private readonly Func<UserId, ReqMapperDbContext> _createContext;

    public IngestionTestHost(string connectionString, Func<UserId, ReqMapperDbContext> createContext)
    {
        _createContext = createContext;
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Ownership:BuiltInUserId"] = TestOwners.Alice.Value.ToString(),
            ["Persistence:ConnectionString"] = connectionString,
            ["Ingestion:DataFolder"] = "data",
            ["Ingestion:MaxFileBytes"] = "104857600",
            ["Ingestion:MaxChunksPerDocument"] = "500",
            ["Ingestion:ChunkCharacterBudget"] = "48000",
            ["Ingestion:ChunkOverlapCharacters"] = "400",
            ["Ingestion:MaxProcessingAttempts"] = "3",
            ["Ingestion:MaxPackageEntries"] = "10000",
            ["Ingestion:MaxPackagePartBytes"] = "268435456",
            ["Ingestion:MaxPackageElementCharacters"] = "4000000",
            ["Ingestion:MinPdfCharactersPerPage"] = "40",
        }).Build();

        _provider = new ServiceCollection()
            .AddLogging()
            .AddSingleton(IngestionData.HostAt(_contentRoot))
            .AddSingleton(configuration)
            .AddApplication()
            .AddInfrastructure(configuration)
            .AddSingleton<IDocumentTextExtractor>(Scripted)
            .BuildServiceProvider(validateScopes: true);
    }

    public ScriptedExtractor Scripted { get; } = new();

    public LocalDocumentFileStore Files => _provider.GetRequiredService<LocalDocumentFileStore>();

    public ChannelIngestionJobScheduler Scheduler => _provider.GetRequiredService<ChannelIngestionJobScheduler>();

    public ActiveIngestionJobs ActiveJobs => _provider.GetRequiredService<ActiveIngestionJobs>();

    public IIngestionProgressFeed Feed => _provider.GetRequiredService<IIngestionProgressFeed>();

    public IngestionWorker CreateWorker() =>
        new(Scheduler, ActiveJobs, _provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<IngestionWorker>.Instance);

    public IngestionRecoveryService CreateRecoveryService() =>
        new(_provider.GetRequiredService<IServiceScopeFactory>(), Files, NullLogger<IngestionRecoveryService>.Instance);

    /// <summary>Stores a project, a Queued document of the owner and its file. Nothing is scheduled.</summary>
    public async Task<RequirementsDocument> AddDocumentAsync(UserId owner, string fileName, string content, CancellationToken cancellationToken)
    {
        RequirementsDocument document = await SaveDocumentAsync(owner, fileName, cancellationToken);
        await StoreFileAsync(document.Id, content, cancellationToken);
        return document;
    }

    public async Task<RequirementsDocument> SaveDocumentAsync(UserId owner, string fileName, CancellationToken cancellationToken)
    {
        Project project = IngestionData.Project(owner);
        RequirementsDocument document = IngestionData.Document(owner, project.Id, fileName);

        await using ReqMapperDbContext context = _createContext(owner);
        context.Projects.Add(project);
        context.RequirementsDocuments.Add(document);
        await context.SaveChangesAsync(cancellationToken);
        return document;
    }

    public async Task StoreFileAsync(DocumentId id, string content, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
        await Files.WriteAsync(id, stream, cancellationToken);
    }

    /// <summary>The document as stored now, or <see langword="null"/> when it is gone.</summary>
    public async Task<RequirementsDocument?> LoadAsync(UserId owner, DocumentId id, CancellationToken cancellationToken)
    {
        await using ReqMapperDbContext context = _createContext(owner);
        return await context.RequirementsDocuments.AsNoTracking().SingleOrDefaultAsync(document => document.Id == id, cancellationToken);
    }

    public async Task<int> CountChunksAsync(UserId owner, DocumentId id, CancellationToken cancellationToken)
    {
        await using ReqMapperDbContext context = _createContext(owner);
        return await context.DocumentChunks.CountAsync(chunk => chunk.DocumentId == id, cancellationToken);
    }

    /// <summary>
    /// Starts watching now (so nothing published later is missed) and completes with every state
    /// published until the document is Ready or Failed.
    /// </summary>
    public Task<IReadOnlyList<DocumentProgress>> WatchUntilFinishedAsync(DocumentId id, CancellationToken cancellationToken) =>
        CollectAsync(Feed.Subscribe(id), cancellationToken);

    /// <summary>A token that ends the test with a clear failure instead of hanging it, if ingestion never finishes.</summary>
    public static CancellationTokenSource WithTimeout(CancellationToken testToken)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(testToken);
        source.CancelAfter(TimeSpan.FromSeconds(30));
        return source;
    }

    private static async Task<IReadOnlyList<DocumentProgress>> CollectAsync(
        ProgressSubscription<DocumentProgress> subscription, CancellationToken cancellationToken)
    {
        List<DocumentProgress> seen = [];
        await using (subscription)
        {
            await foreach (DocumentProgress progress in subscription.ReadAllAsync(cancellationToken))
            {
                seen.Add(progress);
            }
        }

        return seen;
    }

    public async ValueTask DisposeAsync()
    {
        await _provider.DisposeAsync();
        if (Directory.Exists(_contentRoot))
        {
            Directory.Delete(_contentRoot, recursive: true);
        }
    }
}
