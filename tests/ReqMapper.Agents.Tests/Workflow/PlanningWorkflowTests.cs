using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Tests.TestDoubles;

namespace ReqMapper.Agents.Tests.Workflow;

public sealed class PlanningWorkflowTests
{
    private static readonly PlanningRunId _run = new(Guid.Parse("33333333-3333-3333-3333-333333333333"));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static StartPlanning Start(int parallelism) => new(_run, InMemoryDocumentSource.Project, 12, parallelism, TestAllocationPolicy.Default, PlanningPoolScope.EntirePool);

    private static ServiceProvider Host(IChatClient? client, IRequirementsDocumentSource source, InMemoryCheckpointStore store) =>
        AgentServices.Planning(client, source, store);

    private static async Task<List<PlanningUpdate>> Collect(IAsyncEnumerable<PlanningUpdate> updates)
    {
        List<PlanningUpdate> all = [];
        await foreach (PlanningUpdate update in updates.WithCancellation(Token))
        {
            all.Add(update);
        }

        return all;
    }

    private static async Task<List<PlanningUpdate>> RunAsync(IChatClient? client, IRequirementsDocumentSource source, int parallelism, InMemoryCheckpointStore? store = null)
    {
        using ServiceProvider provider = Host(client, source, store ?? new InMemoryCheckpointStore());
        using IServiceScope scope = provider.CreateScope();

        return await Collect(scope.ServiceProvider.GetRequiredService<IPlanningWorkflow>().StartAsync(Start(parallelism), Token));
    }

    [Fact]
    public async Task Seven_chunks_on_three_workers_are_each_sent_once_and_never_more_than_three_at_a_time()
    {
        AnalystChatClient client = new();

        List<PlanningUpdate> updates = await RunAsync(client, new InMemoryDocumentSource(7), parallelism: 3);

        RequirementsDigest digest = updates.OfType<RequirementsAnalysed>().ShouldHaveSingleItem().Digest;
        digest.ChunksAnalysed.ShouldBe(7);
        client.ChunksAsked.Order().ShouldBe(Enumerable.Range(0, 7));
        client.PeakConcurrency.ShouldBeInRange(2, 3);
        digest.Capabilities.Count.ShouldBe(7);
        digest.Technologies.ShouldHaveSingleItem().Technology.ShouldBe("PDF");
    }

    [Fact]
    public async Task Progress_counts_up_to_the_total_and_the_result_comes_last()
    {
        List<PlanningUpdate> updates = await RunAsync(new AnalystChatClient(), new InMemoryDocumentSource(5), parallelism: 2);

        List<StageProgressed> progress = [.. updates.OfType<StageProgressed>().Where(item => item.Stage == PlanningStage.Analysing)];
        progress.ShouldNotBeEmpty();
        progress.Select(item => item.Done).ShouldBe(progress.Select(item => item.Done).Order());
        progress.ShouldAllBe(item => item.Total == 5);
        progress[^1].Done.ShouldBe(5);
        updates.IndexOf(progress[^1]).ShouldBeLessThan(updates.FindIndex(item => item is RequirementsAnalysed));
    }

    [Fact]
    public async Task A_chunk_that_fails_once_is_recovered_by_the_retry_pass()
    {
        AnalystChatClient client = new() { ReplyFor = (chunk, attempt) => chunk == 2 && attempt <= 2 ? "not json" : null };

        List<PlanningUpdate> updates = await RunAsync(client, new InMemoryDocumentSource(4), parallelism: 2);

        updates.OfType<RequirementsAnalysed>().ShouldHaveSingleItem().Digest.ChunksAnalysed.ShouldBe(4);
        client.ChunksAsked.Count(asked => asked == 2).ShouldBe(3);
    }

    [Fact]
    public async Task A_chunk_that_keeps_failing_ends_the_run_with_the_counts()
    {
        AnalystChatClient client = new() { ReplyFor = (chunk, _) => chunk == 1 ? "not json" : null };

        List<PlanningUpdate> updates = await RunAsync(client, new InMemoryDocumentSource(4), parallelism: 2);

        RunFailed failed = updates[^1].ShouldBeOfType<RunFailed>();
        failed.Code.ShouldBe(FailureCode.ChunksNotAnalysed);
        failed.Message.ShouldContain("1 of 4");
        updates.OfType<RequirementsAnalysed>().ShouldBeEmpty();
    }

    [Fact]
    public async Task Findings_without_a_verified_quote_are_dropped_and_the_chunk_still_counts()
    {
        const string Invented = """{"capabilities":[{"name":"Ghost","statement":"s","quotes":["a sentence that is not in the document"]}],"technologies":[]}""";
        AnalystChatClient client = new() { ReplyFor = (_, _) => Invented };

        List<PlanningUpdate> updates = await RunAsync(client, new InMemoryDocumentSource(3), parallelism: 2);

        RequirementsDigest digest = updates.OfType<RequirementsAnalysed>().ShouldHaveSingleItem().Digest;
        digest.Capabilities.ShouldBeEmpty();
        digest.Evidence.ShouldBeEmpty();
        digest.ChunksAnalysed.ShouldBe(3);
    }

    [Fact]
    public async Task Without_a_model_the_run_reports_it_instead_of_throwing()
    {
        List<PlanningUpdate> updates = await RunAsync(client: null, new InMemoryDocumentSource(3), parallelism: 2);

        updates.ShouldHaveSingleItem().ShouldBeOfType<RunFailed>().Code.ShouldBe(FailureCode.LlmNotConfigured);
    }

    [Fact]
    public async Task An_unexpected_error_inside_a_step_becomes_an_unexpected_failure()
    {
        List<PlanningUpdate> updates = await RunAsync(new AnalystChatClient(), new InMemoryDocumentSource(3, failOnCount: new IOException("disk gone")), parallelism: 2);

        RunFailed failed = updates[^1].ShouldBeOfType<RunFailed>();
        failed.Code.ShouldBe(FailureCode.Unexpected);
        failed.Message.ShouldNotContain("disk gone");
    }

    [Fact]
    public async Task A_timeout_outside_the_model_calls_becomes_an_unexpected_failure()
    {
        List<PlanningUpdate> updates = await RunAsync(
            new AnalystChatClient(), new InMemoryDocumentSource(3, failOnCount: new TaskCanceledException("timed out")), parallelism: 2);

        updates[^1].ShouldBeOfType<RunFailed>().Code.ShouldBe(FailureCode.Unexpected);
    }

    [Fact]
    public async Task A_chunk_whose_model_call_times_out_is_tried_again_and_the_run_goes_on()
    {
        AnalystChatClient client = new()
        {
            ReplyFor = (chunk, attempt) => chunk == 1 && attempt == 1 ? throw new TaskCanceledException("timed out") : null,
        };

        List<PlanningUpdate> updates = await RunAsync(client, new InMemoryDocumentSource(3), parallelism: 2);

        updates.OfType<RequirementsAnalysed>().ShouldHaveSingleItem().Digest.ChunksAnalysed.ShouldBe(3);
        client.ChunksAsked.Count(chunk => chunk == 1).ShouldBe(2);
    }

    [Fact]
    public async Task A_run_cancelled_after_the_first_batch_resumes_without_asking_for_finished_chunks_again()
    {
        InMemoryCheckpointStore store = new();
        using CancellationTokenSource cancel = new();
        AnalystChatClient first = new() { OnCall = calls => CancelOnFifthCall(calls, cancel) };
        using (ServiceProvider provider = Host(first, new InMemoryDocumentSource(7), store))
        {
            using IServiceScope scope = provider.CreateScope();
            IPlanningWorkflow workflow = scope.ServiceProvider.GetRequiredService<IPlanningWorkflow>();

            await Should.ThrowAsync<OperationCanceledException>(async () =>
            {
                await foreach (PlanningUpdate update in workflow.StartAsync(Start(2), cancel.Token))
                {
                    update.ShouldNotBeOfType<RunFailed>();
                }
            });
        }

        store.Saved.ShouldNotBeEmpty();
        AnalystChatClient second = new();
        using ServiceProvider resumedProvider = Host(second, new InMemoryDocumentSource(7), store);
        using IServiceScope resumedScope = resumedProvider.CreateScope();
        List<PlanningUpdate> updates = await Collect(
            resumedScope.ServiceProvider.GetRequiredService<IPlanningWorkflow>().ResumeAfterInterruptionAsync(new ResumePlanning(_run, 2), Token));

        updates.OfType<RequirementsAnalysed>().ShouldHaveSingleItem().Digest.ChunksAnalysed.ShouldBe(7);
        updates[^1].ShouldBeOfType<BlueprintAwaitingReview>();
        second.ChunksAsked.Order().ShouldBe([4, 5, 6]);
    }

    [Fact]
    public async Task A_checkpoint_resumed_with_another_parallelism_is_reported_as_not_resumable()
    {
        InMemoryCheckpointStore store = new();
        await RunAsync(new AnalystChatClient(), new InMemoryDocumentSource(4), parallelism: 2, store);

        using ServiceProvider provider = Host(new AnalystChatClient(), new InMemoryDocumentSource(4), store);
        using IServiceScope scope = provider.CreateScope();
        List<PlanningUpdate> updates = await Collect(
            scope.ServiceProvider.GetRequiredService<IPlanningWorkflow>().ResumeAfterInterruptionAsync(new ResumePlanning(_run, 3), Token));

        updates.ShouldHaveSingleItem().ShouldBeOfType<RunFailed>().Code.ShouldBe(FailureCode.CheckpointNotResumable);
    }

    [Fact]
    public async Task A_run_with_no_chunks_finishes_with_an_empty_digest()
    {
        List<PlanningUpdate> updates = await RunAsync(new AnalystChatClient(), new InMemoryDocumentSource(0), parallelism: 2);

        RequirementsDigest digest = updates.OfType<RequirementsAnalysed>().ShouldHaveSingleItem().Digest;
        digest.ChunksAnalysed.ShouldBe(0);
        digest.Capabilities.ShouldBeEmpty();
    }

    private static void CancelOnFifthCall(int calls, CancellationTokenSource cancel)
    {
        const int FirstCallOfTheSecondBatch = 5;
        if (calls == FirstCallOfTheSecondBatch)
        {
            cancel.Cancel();
        }
    }
}
