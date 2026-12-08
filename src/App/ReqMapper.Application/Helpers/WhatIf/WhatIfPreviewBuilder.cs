using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Models.WhatIf;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Helpers.WhatIf;

/// <summary>
/// Checks changes against a plan version, edits a copy of its content, dry-runs the allocation once and describes the
/// result. Nothing is saved. Parse, check and apply all go through here, so apply re-checks exactly what the
/// user saw, with today's pool.
/// </summary>
public sealed class WhatIfPreviewBuilder(
    ITeamMemberRepository team,
    WhatIfChangeChecker checker,
    WhatIfContentEditor editor,
    WhatIfImpactCalculator impact)
{
    /// <summary>The people a message can name against <paramref name="basedOn"/>, with today's pool.</summary>
    public async Task<WhatIfPeople> PeopleAsync(StoredPlanVersion basedOn, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(basedOn);

        return WhatIfPeople.Build(basedOn.Content, await team.ListAsync(cancellationToken));
    }

    /// <summary>
    /// Builds the preview of changes a client sends back (check and apply): the model is not asked again, and a name that
    /// is still open or unknown is resolved again, so it stays a question or a rejection.
    /// </summary>
    public async Task<WhatIfEvaluation> BuildFromRequestsAsync(
        StoredPlanVersion basedOn, IReadOnlyList<WhatIfChangeRequest> requests, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requests);

        WhatIfPeople people = await PeopleAsync(basedOn, cancellationToken);

        return await BuildAsync(
            basedOn, [.. requests.Select(request => WhatIfParseMapper.Restore(request, people))], hasUnrecognisedText: false, cancellationToken);
    }

    public async Task<WhatIfEvaluation> BuildAsync(
        StoredPlanVersion basedOn, IReadOnlyList<WhatIfProposedChange> items, bool hasUnrecognisedText, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(basedOn);
        ArgumentNullException.ThrowIfNull(items);

        PlanContent content = basedOn.Content;
        IReadOnlyList<TeamMember> pool = await team.ListAsync(cancellationToken);
        WhatIfPeople people = WhatIfPeople.Build(content, pool);

        IReadOnlyList<WhatIfVerdict> verdicts = checker.Check(items, content, people);
        PlanContent? edited = null;
        WhatIfImpactResponse? effect = null;

        List<WhatIfVerdict> ready = [.. verdicts.Where(verdict => verdict.IsReady)];
        if (ready.Count > 0)
        {
            WhatIfDryRun run = impact.Run(content, editor.Edit(content, ready, pool), verdicts, people);
            verdicts = run.Verdicts;
            edited = run.Content;
            effect = run.Impact;
        }

        WhatIfPreviewResponse preview = Describe(basedOn, verdicts, people, hasUnrecognisedText, effect);

        return preview.CanApply
            ? new WhatIfEvaluation(preview, edited, [.. verdicts.Select(verdict => verdict.Change).OfType<WhatIfChange>()])
            : new WhatIfEvaluation(preview, null, []);
    }

    private static WhatIfPreviewResponse Describe(
        StoredPlanVersion basedOn, IReadOnlyList<WhatIfVerdict> verdicts, WhatIfPeople people, bool hasUnrecognisedText, WhatIfImpactResponse? effect)
    {
        Dictionary<string, PlanTask> tasks = basedOn.Content.Tasks.ToDictionary(task => task.TaskId);
        List<WhatIfChangeResponse> changes = [.. verdicts.Select((verdict, index) => Describe(index, verdict, people, tasks))];
        List<WhatIfQuestionResponse> questions =
        [
            .. verdicts
                .Select((verdict, index) => (verdict, index))
                .Where(pair => pair.verdict.Status == WhatIfChangeStatuses.NeedsChoice)
                .Select(pair => new WhatIfQuestionResponse(
                    pair.index,
                    pair.verdict.Item.MentionedName ?? string.Empty,
                    [.. pair.verdict.Item.Candidates.Select(person => new WhatIfQuestionOptionResponse(
                        person.Id, person.Name, person.WeeklyHours, person.Skills, person.OnPlan))])),
        ];

        bool canApply = changes.Count > 0 && questions.Count == 0 && verdicts.All(verdict => verdict.IsReady);

        return new WhatIfPreviewResponse(
            basedOn.Version.Id.Value, basedOn.Version.Number, changes, questions, hasUnrecognisedText, canApply, effect);
    }

    private static WhatIfChangeResponse Describe(int index, WhatIfVerdict verdict, WhatIfPeople people, Dictionary<string, PlanTask> tasks)
    {
        WhatIfChangeRequest request = verdict.Request;
        WhatIfChange? change = verdict.Change;
        Guid? memberId = change?.MemberId ?? request.MemberId;
        string? taskId = change?.TaskId ?? request.TaskId;
        string? taskTitle = taskId is not null && tasks.TryGetValue(taskId, out PlanTask? task) ? task.Title : null;

        return new WhatIfChangeResponse(
            index,
            request.Kind,
            verdict.Status,
            request,
            memberId,
            memberId is { } id ? people.Find(id)?.Name : null,
            verdict.Item.MentionedName,
            taskTitle is null ? null : taskId,
            taskTitle,
            verdict.Item.TaskMention,
            change?.LeaveWeeks ?? request.LeaveWeeks,
            change?.LeaveHours ?? request.LeaveHours,
            change?.FromWeeklyHours,
            change?.ToWeeklyHours ?? request.WeeklyHours,
            change?.PlaceholderLabel ?? request.PlaceholderLabel,
            request.PlaceholderSkills,
            verdict.Reason?.ToString());
    }
}
