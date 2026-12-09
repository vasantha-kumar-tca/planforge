using System.Runtime.CompilerServices;
using Microsoft.Agents.AI.Workflows;
using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Workflow;

/// <summary>
/// Reads the events of one workflow run and yields its updates. The stream ends at a final update
/// (<see cref="RunFailed"/>, <see cref="ClarificationRequested"/> or <see cref="PlanProposed"/>, the latter once its step is checkpointed) or at a pause: a pending request is yielded only
/// once the checkpoint that holds it is saved, so a host that reacts to it can always resume.
/// </summary>
internal static class PlanningRunStream
{
    /// <summary>
    /// Streams the run. With <paramref name="answer"/> the first pending request it accepts is answered, and the run
    /// continues; without it the run is only watched, and a pending request ends the stream. A run that ends with nothing pending and no answer sent (a finished run) throws <see cref="InvalidDataException"/>, never waits.
    /// </summary>
    /// <param name="open">Starts or resumes the run.</param>
    /// <param name="answer">Returns the response for a request it accepts, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels the watch.</param>
    public static async IAsyncEnumerable<PlanningUpdate> RunAsync(
        Func<ValueTask<StreamingRun>> open,
        Func<ExternalRequest, ExternalResponse?>? answer,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using StreamingRun run = await open();
        PlanningUpdate? paused = null;
        PlanningUpdate? plan = null;
        bool checkpointed = false;
        bool answered = false;
        bool restoring = true;
        bool watchAgain = true;

        // The watch ends at every halt instead of waiting for input, so a restored run with nothing left to do ends it
        // too. After an answer the run is watched again.
        while (watchAgain)
        {
            watchAgain = false;

            await foreach (WorkflowEvent workflowEvent in run.WatchStreamAsync(blockOnPendingRequest: false, cancellationToken))
            {
                // A restored run announces its start and its pending requests before the first superstep begins.
                restoring &= workflowEvent is WorkflowStartedEvent or RequestInfoEvent;

                if (workflowEvent is RequestInfoEvent info)
                {
                    // Only a request announced before any step ran was restored from a checkpoint and is for the caller to
                    // answer. One a re-run step raises is new: it is never answered here, and is reported once saved.
                    ExternalResponse? response = answered || !restoring ? null : answer?.Invoke(info.Request);
                    if (response is not null)
                    {
                        answered = true;
                        checkpointed = false;
                        await run.SendResponseAsync(response);
                        watchAgain = true;
                        break;
                    }

                    paused = PlanningEventMapper.MapRequest(info.Request);
                }
                else if (workflowEvent is SuperStepCompletedEvent step)
                {
                    checkpointed = step.CompletionInfo is { Checkpoint: not null, HasPendingRequests: true };

                    if (plan is not null)
                    {
                        yield return plan;
                        yield break;
                    }
                }
                else if (PlanningEventMapper.Map(workflowEvent) is { } update)
                {
                    // The plan is held until the step that made it is checkpointed, so a host that saves it never races a
                    // checkpoint that is still being written.
                    if (update is PlanProposed)
                    {
                        plan = update;
                        continue;
                    }

                    yield return update;
                    if (update is RunFailed or ClarificationRequested)
                    {
                        yield break;
                    }
                }

                if (paused is not null && checkpointed)
                {
                    yield return paused;
                    yield break;
                }
            }

            // The framework ends the stream quietly when the token is cancelled; a cancelled run is not a finished one.
            cancellationToken.ThrowIfCancellationRequested();
        }

        if (plan is not null)
        {
            yield return plan;
            yield break;
        }

        if (paused is null)
        {
            throw answer is not null && !answered
                ? new InvalidDataException("The run has nothing pending to answer.")
                : new InvalidOperationException("The workflow ended without a result.");
        }

        yield return paused;
    }
}
