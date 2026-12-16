using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Services.Planning;
using PlanForge.Domain.Ownership;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Infrastructure.Persistence.Repositories;
using PlanForge.Infrastructure.Planning;

using DomainRunId = PlanForge.Domain.Planning.PlanningRunId;

namespace PlanForge.Infrastructure.Tests.TestData;

/// <summary>
/// The app's real planning wiring on a throwaway database, with <see cref="FakePlanningWorkflow"/> in
/// place of the LLM-backed workflow and no hosted service started: tests start the worker or the
/// recovery service themselves.
/// </summary>
internal sealed class PlanningTestHost : IAsyncDisposable
{
    private const int PollMilliseconds = 25;

    private readonly ServiceProvider _provider;
    private readonly string _connectionString;

    public PlanningTestHost(
        string connectionString, int maxResumeAttempts = 3, IChatClient? chatClient = null, UserId? ownerWhoseSchedulingFails = null)
    {
        _connectionString = connectionString;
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
            ["PlanningRuns:MaxResumeAttempts"] = maxResumeAttempts.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Planning:Allocation:CapacityCeiling"] = "0.8",
            ["Planning:Allocation:MinimumSplitHours"] = "4",
            ["Planning:Allocation:MaxTaskHours"] = "400",
        }).Build();

        ServiceCollection services = [];
        services
            .AddLogging()
            .AddSingleton(IngestionData.HostAt(Path.GetTempPath()))
            .AddSingleton(configuration)
            .AddApplication()
            .AddInfrastructure(configuration);

        // With a chat client the real workflow runs over the real stores; without one a fake replays updates.
        if (chatClient is null)
        {
            services
                .RemoveAll<IPlanningWorkflow>()
                .AddSingleton(Workflow)
                .AddScoped<IPlanningWorkflow>(provider => provider.GetRequiredService<FakePlanningWorkflow>());
        }
        else
        {
            services.AddSingleton(chatClient);
        }

        if (ownerWhoseSchedulingFails is { } brokenOwner)
        {
            services
                .RemoveAll<IPlanningJobScheduler>()
                .AddSingleton<IPlanningJobScheduler>(
                    provider => new FailsForOwnerJobScheduler(brokenOwner, provider.GetRequiredService<ChannelPlanningJobScheduler>()));
        }

        _provider = services.BuildServiceProvider(validateScopes: true);
    }

    public FakePlanningWorkflow Workflow { get; } = new();

    /// <summary>The topology version of the workflow this host runs: the fake one, or the real one when a chat client was given.</summary>
    public int WorkflowTopologyVersion
    {
        get
        {
            using IServiceScope scope = _provider.CreateScope();
            return scope.ServiceProvider.GetRequiredService<IPlanningWorkflow>().TopologyVersion;
        }
    }

    public ChannelPlanningJobScheduler Scheduler => _provider.GetRequiredService<ChannelPlanningJobScheduler>();

    public PlanningJobWorker CreateWorker() =>
        new(Scheduler, _provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<PlanningJobWorker>.Instance);

    public PlanningRecoveryService CreateRecoveryService() =>
        new(_provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<PlanningRecoveryService>.Instance);

    /// <summary>Takes the jobs queued so far off the scheduler, in order.</summary>
    public IReadOnlyList<PlanningJob> DrainScheduledJobs()
    {
        List<PlanningJob> jobs = [];
        while (Scheduler.Reader.TryRead(out PlanningJob? job))
        {
            jobs.Add(job);
        }

        return jobs;
    }

    public async Task<PlanningRun> LoadRunAsync(UserId owner, DomainRunId id, CancellationToken cancellationToken)
    {
        await using PlanForgeDbContext context = PlanForgeContexts.Create(_connectionString, owner);
        return await context.PlanningRuns.AsNoTracking().SingleAsync(run => run.Id == id, cancellationToken);
    }

    public async Task<bool> HasDigestAsync(UserId owner, DomainRunId id, CancellationToken cancellationToken)
    {
        await using PlanForgeDbContext context = PlanForgeContexts.Create(_connectionString, owner);
        var repository = new PlanningRunRepository(context, TimeProvider.System);
        return await repository.FindDigestAsync(id, cancellationToken) is not null;
    }

    public async Task<bool> HasProposedBlueprintAsync(UserId owner, DomainRunId id, CancellationToken cancellationToken) =>
        await FindBlueprintAsync(owner, id, cancellationToken) is not null;

    public async Task<bool> HasApprovedBlueprintAsync(UserId owner, DomainRunId id, CancellationToken cancellationToken) =>
        (await FindBlueprintAsync(owner, id, cancellationToken))?.Approved is not null;

    public async Task StoreProposedBlueprintAsync(
        UserId owner, DomainRunId id, TechBlueprint blueprint, CancellationToken cancellationToken)
    {
        await using PlanForgeDbContext context = PlanForgeContexts.Create(_connectionString, owner);
        var repository = new PlanningRunRepository(context, TimeProvider.System);
        await repository.StoreProposedBlueprintAsync(id, blueprint, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
    }

    private async Task<StoredBlueprint?> FindBlueprintAsync(UserId owner, DomainRunId id, CancellationToken cancellationToken)
    {
        await using PlanForgeDbContext context = PlanForgeContexts.Create(_connectionString, owner);
        return await new PlanningRunRepository(context, TimeProvider.System).FindBlueprintAsync(id, cancellationToken);
    }

    public async Task<StoredPlanVersion?> FindLatestPlanVersionAsync(UserId owner, ProjectId projectId, CancellationToken cancellationToken)
    {
        await using PlanForgeDbContext context = PlanForgeContexts.Create(_connectionString, owner);
        return await new PlanVersionRepository(context).FindLatestAsync(projectId, cancellationToken);
    }

    public async Task<bool> HasCheckpointAsync(UserId owner, DomainRunId id, CancellationToken cancellationToken)
    {
        await using PlanForgeDbContext context = PlanForgeContexts.Create(_connectionString, owner);
        return await context.WorkflowCheckpoints.AnyAsync(checkpoint => checkpoint.RunId == id, cancellationToken);
    }

    /// <summary>
    /// Waits until the run has no checkpoint. A finished run is saved as completed first and its checkpoint is deleted
    /// right after, so a test that stops the worker at once could cancel the deletion; this waits for it instead.
    /// </summary>
    public async Task WaitUntilCheckpointsDeletedAsync(UserId owner, DomainRunId id, CancellationToken cancellationToken)
    {
        while (await HasCheckpointAsync(owner, id, cancellationToken))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(PollMilliseconds), cancellationToken);
        }
    }

    public async Task SaveCheckpointAsync(UserId owner, DomainRunId id, CancellationToken cancellationToken)
    {
        await using PlanForgeDbContext context = PlanForgeContexts.Create(_connectionString, owner);
        context.WorkflowCheckpoints.Add(WorkflowCheckpoint.Create(owner, id, "cp-1", null, "{}", PlanningData.Now));
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Waits until the run is no longer running and returns it. Ends with the token's cancellation if it never finishes.</summary>
    public async Task<PlanningRun> WaitUntilFinishedAsync(UserId owner, DomainRunId id, CancellationToken cancellationToken)
    {
        while (true)
        {
            PlanningRun run = await LoadRunAsync(owner, id, cancellationToken);
            if (run.Status != PlanningRunStatus.Running)
            {
                return run;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(PollMilliseconds), cancellationToken);
        }
    }

    /// <summary>A token that ends the test with a clear failure instead of hanging it, if a run never finishes.</summary>
    public static CancellationTokenSource WithTimeout(CancellationToken testToken)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(testToken);
        source.CancelAfter(TimeSpan.FromSeconds(30));
        return source;
    }

    public ValueTask DisposeAsync() => _provider.DisposeAsync();
}
