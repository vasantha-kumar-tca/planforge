using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Infrastructure.Persistence.Configurations;

namespace ReqMapper.Infrastructure.Persistence.Repositories;

/// <summary>
/// Stores plan versions in PostgreSQL. It never filters by owner: the context's owner filter does (ADR 0012).
/// The content is the agents library's types, so it is stored as JSON in the version's shadow <c>Content</c>
/// column and read back whole. The matcher's review is stored beside it in the nullable <c>Commentary</c> column and the
/// risk reviewer's in <c>RiskReview</c>, each written once with a conditional update.
/// </summary>
public sealed class PlanVersionRepository(ReqMapperDbContext context) : IPlanVersionRepository
{
    private static readonly JsonSerializerOptions _json = CreateJsonOptions();

    public Task<StoredPlanVersion?> FindLatestAsync(ProjectId projectId, CancellationToken cancellationToken) =>
        FirstAsync(context.PlanVersions.Where(version => version.ProjectId == projectId).OrderByDescending(version => version.Number), cancellationToken);

    public Task<StoredPlanVersion?> FindAsync(ProjectId projectId, PlanVersionId versionId, CancellationToken cancellationToken) =>
        FirstAsync(context.PlanVersions.Where(version => version.ProjectId == projectId && version.Id == versionId), cancellationToken);

    public async Task<IReadOnlyList<PlanVersionHistoryEntry>> ListAsync(ProjectId projectId, CancellationToken cancellationToken)
    {
        List<HistoryRow> rows = await HistoryQuery(projectId).ToListAsync(cancellationToken);

        return [.. rows.Select(row => new PlanVersionHistoryEntry(
            row.Id, row.RunId, row.Number, row.CreatedAt, row.BasedOnVersionId, row.RestoredFrom, row.EstimateChange, row.PinChanges?.Count ?? 0, row.AppliedSuggestionId, row.WhatIfChanges))];
    }

    /// <summary>Selects only the history columns, so the plan's Content, Commentary and RiskReview are never read for the list.</summary>
    internal IQueryable<HistoryRow> HistoryQuery(ProjectId projectId) =>
        context.PlanVersions
            .AsNoTracking()
            .Where(version => version.ProjectId == projectId)
            .OrderByDescending(version => version.Number)
            .Select(version => new HistoryRow(
                version.Id,
                version.RunId,
                version.Number,
                version.CreatedAt,
                version.BasedOnVersionId,
                version.RestoredFrom,
                version.EstimateChange,
                version.PinChanges,
                version.AppliedSuggestionId,
                version.WhatIfChanges));

    internal sealed record HistoryRow(
        PlanVersionId Id,
        PlanningRunId RunId,
        int Number,
        DateTimeOffset CreatedAt,
        PlanVersionId? BasedOnVersionId,
        RestoredFrom? RestoredFrom,
        EstimateChange? EstimateChange,
        IReadOnlyList<PinChange>? PinChanges,
        string? AppliedSuggestionId,
        IReadOnlyList<WhatIfChange> WhatIfChanges);

    public async Task<int> NextNumberAsync(ProjectId projectId, CancellationToken cancellationToken)
    {
        int? highest = await context.PlanVersions
            .Where(version => version.ProjectId == projectId)
            .MaxAsync(version => (int?)version.Number, cancellationToken);

        return (highest ?? 0) + 1;
    }

    public void Add(PlanVersion version, PlanContent content, RiskReview? riskReview)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(content);

        context.PlanVersions.Add(version);
        context.Entry(version).Property<string>(PlanVersionConfiguration.ContentColumn).CurrentValue =
            JsonSerializer.Serialize(content, _json);
        context.Entry(version).Property<string?>(PlanVersionConfiguration.RiskReviewColumn).CurrentValue =
            riskReview is null ? null : JsonSerializer.Serialize(riskReview, _json);
    }

    public async Task<bool> TryAddAsync(PlanVersion version, PlanContent content, CancellationToken cancellationToken)
    {
        Add(version, content, riskReview: null);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (PlanVersionNumberConflict.IsCausedBy(exception))
        {
            context.Entry(version).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<bool> TrySetCommentaryAsync(
        ProjectId projectId, PlanVersionId versionId, AllocationReview review, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(review);

        string json = JsonSerializer.Serialize(review, _json);
        int updated = await context.PlanVersions
            .Where(version => version.ProjectId == projectId
                && version.Id == versionId
                && EF.Property<string?>(version, PlanVersionConfiguration.CommentaryColumn) == null)
            .ExecuteUpdateAsync(
                set => set.SetProperty(version => EF.Property<string?>(version, PlanVersionConfiguration.CommentaryColumn), json),
                cancellationToken);

        return updated > 0;
    }

    public async Task<bool> TrySetRiskReviewAsync(
        ProjectId projectId, PlanVersionId versionId, RiskReview review, PlanContent content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(review);
        ArgumentNullException.ThrowIfNull(content);

        string json = JsonSerializer.Serialize(review, _json);
        string contentJson = JsonSerializer.Serialize(content, _json);
        int updated = await context.PlanVersions
            .Where(version => version.ProjectId == projectId
                && version.Id == versionId
                && EF.Property<string?>(version, PlanVersionConfiguration.RiskReviewColumn) == null)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(version => EF.Property<string?>(version, PlanVersionConfiguration.RiskReviewColumn), json)
                    .SetProperty(version => EF.Property<string>(version, PlanVersionConfiguration.ContentColumn), contentJson),
                cancellationToken);

        return updated > 0;
    }

    private static async Task<StoredPlanVersion?> FirstAsync(IQueryable<PlanVersion> query, CancellationToken cancellationToken)
    {
        var row = await query
            .AsNoTracking()
            .Select(version => new
            {
                Version = version,
                Json = EF.Property<string>(version, PlanVersionConfiguration.ContentColumn),
                CommentaryJson = EF.Property<string?>(version, PlanVersionConfiguration.CommentaryColumn),
                RiskReviewJson = EF.Property<string?>(version, PlanVersionConfiguration.RiskReviewColumn),
            })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : new StoredPlanVersion(
                row.Version,
                JsonSerializer.Deserialize<PlanContent>(row.Json, _json)
                    ?? throw new InvalidOperationException("A stored plan is empty."),
                row.CommentaryJson is null ? null : JsonSerializer.Deserialize<AllocationReview>(row.CommentaryJson, _json),
                row.RiskReviewJson is null ? null : JsonSerializer.Deserialize<RiskReview>(row.RiskReviewJson, _json));
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
