using System.Runtime.CompilerServices;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.Progress;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Services.Planning;
using PlanForge.Application.Helpers.Planning;
using PlanForge.Application.Models.Planning;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Planning;

/// <summary>
/// Opens a stream of a run's states: first its saved state (so a client that reconnects gets the current
/// one), then every saved change and line of draft text until the run waits for the user or ends (anything but Running). NotFound
/// is returned before any stream exists. The handler subscribes before it reads the saved state, so a change
/// in between is not lost; at worst a state repeats. A state older than the one already sent is dropped; draft text is never dropped for its age.
/// The caller must enumerate the stream, which releases the subscription when it ends.
/// </summary>
public sealed class WatchPlanningRunHandler(
    IPlanningRunRepository runs, IPlanningProgressFeed feed, PlanningRunPresenter presenter)
{
    public async Task<Result<IAsyncEnumerable<PlanningRunEvent>>> HandleAsync(
        WatchPlanningRunQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        // An empty GUID cannot be an ID, and no run can have it.
        if (query.RunId == Guid.Empty)
        {
            return Result.Failure<IAsyncEnumerable<PlanningRunEvent>>(PlanningRunErrors.RunNotFound);
        }

        ProgressSubscription<PlanningRunEvent> subscription = feed.Subscribe(new PlanningRunId(query.RunId));
        bool handedToStream = false;
        try
        {
            Result<PlanningRun> found = await runs.FindInProjectAsync(query.ProjectId, query.RunId, cancellationToken);
            if (found.IsFailure)
            {
                return Result.Failure<IAsyncEnumerable<PlanningRunEvent>>(found.Errors);
            }

            PlanningRunResponse snapshot = await presenter.ViewAsync(found.Value, cancellationToken);
            handedToStream = true;
            return Result.Success(StreamAsync(snapshot, subscription, cancellationToken));
        }
        finally
        {
            if (!handedToStream)
            {
                await subscription.DisposeAsync();
            }
        }
    }

    private static async IAsyncEnumerable<PlanningRunEvent> StreamAsync(
        PlanningRunResponse snapshot,
        ProgressSubscription<PlanningRunEvent> subscription,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using (subscription)
        {
            yield return new PlanningRunSnapshot(snapshot);
            if (snapshot.IsFinished)
            {
                yield break;
            }

            DateTimeOffset latest = snapshot.UpdatedAt;
            await foreach (PlanningRunEvent item in subscription.ReadAllAsync(cancellationToken))
            {
                // Draft text has no time: it passes, and only a snapshot can end the stream.
                if (item is not PlanningRunSnapshot update)
                {
                    yield return item;
                    continue;
                }

                // Published before the snapshot was read, so the snapshot already includes it.
                if (update.Run.UpdatedAt < latest)
                {
                    continue;
                }

                latest = update.Run.UpdatedAt;
                yield return update;
                if (update.Run.IsFinished)
                {
                    yield break;
                }
            }
        }
    }
}
