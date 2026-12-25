using HorusVis.Business.Contracts;
using HorusVis.Business.Models.Reports;
using HorusVis.Data.Enums;
using HorusVis.Data.Horusvis.Entities;
using HorusVis.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HorusVis.Business.Services;

public sealed class ReportsService(
    HorusVisDbContext dbContext,
    IRecommendationService recommendationService,
    IReportExportService exportService) : IReportsService
{
    public async Task<ReportScope> ResolveScopeAsync(
        Guid? projectId, Guid callerId, bool isAdmin, CancellationToken ct)
    {
        if (isAdmin)
            return new ReportScope(projectId is null ? null : [projectId.Value]);

        var memberOf = await dbContext.Set<Project>()
            .Where(p => p.OwnerUserId == callerId
                        || dbContext.Set<ProjectMember>().Any(m => m.ProjectId == p.Id
                                                                   && m.UserId == callerId
                                                                   && m.MemberStatus == MemberStatus.Active))
            .Select(p => p.Id)
            .ToListAsync(ct);

        if (projectId is null)
            return new ReportScope(memberOf);

        if (!memberOf.Contains(projectId.Value))
            throw new UnauthorizedAccessException("Caller is not an active member of this project.");

        return new ReportScope([projectId.Value]);
    }

    private static (bool All, IReadOnlyCollection<Guid> Ids) Filter(ReportScope scope)
        => (scope.ProjectIds is null, scope.ProjectIds ?? []);

    public async Task<ReportDashboardDto> GetDashboardAsync(ReportScope scope, int days, CancellationToken ct)
    {
        var (all, ids) = Filter(scope);
        var now = DateTimeOffset.UtcNow;
        var since = now.AddDays(-days);
        var previousSince = since.AddDays(-days);

        var issues = dbContext.Set<Issue>().Where(i => all || ids.Contains(i.ProjectId));
        var doneTasks = dbContext.Set<WorkTask>()
            .Where(t => t.Status == WorkTaskStatus.Done && (all || ids.Contains(t.ProjectId)));

        var active = issues.Where(i => i.Status != IssueStatus.Closed);
        // Issues that were still open when the current period began.
        var activeBefore = issues.Where(i => i.OpenedAt <= since
                                             && (i.Status != IssueStatus.Closed || i.ClosedAt > since));

        var activeBugs = await active.CountAsync(ct);
        var previousActiveBugs = await activeBefore.CountAsync(ct);

        var critCount = await active.CountAsync(i => i.Priority == WorkTaskPriority.Critical, ct);
        var previousCritCount = await activeBefore.CountAsync(i => i.Priority == WorkTaskPriority.Critical, ct);

        var avgClose = await issues
            .Where(i => i.ClosedAt >= since)
            .Select(i => (double?)(i.ClosedAt!.Value - i.OpenedAt).TotalHours)
            .AverageAsync(ct);
        var previousAvgClose = await issues
            .Where(i => i.ClosedAt >= previousSince && i.ClosedAt < since)
            .Select(i => (double?)(i.ClosedAt!.Value - i.OpenedAt).TotalHours)
            .AverageAsync(ct);

        var velocity = await doneTasks
            .Where(t => t.CompletedAt >= since)
            .SumAsync(t => t.PlanEstimate ?? 0m, ct);
        var previousVelocity = await doneTasks
            .Where(t => t.CompletedAt >= previousSince && t.CompletedAt < since)
            .SumAsync(t => t.PlanEstimate ?? 0m, ct);

        return new ReportDashboardDto(
            activeBugs,
            avgClose,
            velocity,
            critCount,
            PercentChange(activeBugs, previousActiveBugs),
            PercentChange(avgClose, previousAvgClose),
            PercentChange((double)velocity, (double)previousVelocity),
            PercentChange(critCount, previousCritCount));
    }

    // Null when there is nothing to compare against.
    private static double? PercentChange(double? current, double? previous)
        => current is null || previous is null or 0
            ? null
            : (current.Value - previous.Value) / previous.Value * 100;

    public async Task<IReadOnlyList<ReportProjectDto>> GetProjectsAsync(ReportScope scope, CancellationToken ct)
    {
        var (all, ids) = Filter(scope);

        return await dbContext.Set<Project>()
            .Where(p => all || ids.Contains(p.Id))
            .OrderBy(p => p.ProjectName)
            .Select(p => new ReportProjectDto(p.Id, p.ProjectKey, p.ProjectName))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<BugDensityItemDto>> GetBugDensityAsync(
        ReportScope scope, int days, CancellationToken ct)
    {
        var (all, ids) = Filter(scope);
        var since = DateTimeOffset.UtcNow.AddDays(-days);

        // Everything still unresolved, plus issues closed within the period.
        var result = await dbContext.Set<Issue>()
            .Where(i => i.TaskId.HasValue
                        && (i.Status != IssueStatus.Closed || i.ClosedAt >= since)
                        && (all || ids.Contains(i.ProjectId)))
            .Join(dbContext.Set<WorkTask>(),
                  i => i.TaskId,
                  t => (Guid?)t.Id,
                  (i, t) => new { i, t.FeatureAreaId })
            .Where(x => x.FeatureAreaId.HasValue)
            .Join(dbContext.Set<FeatureArea>(),
                  x => x.FeatureAreaId,
                  fa => (Guid?)fa.Id,
                  (x, fa) => new { x.i, AreaName = fa.AreaName })
            .GroupBy(x => x.AreaName)
            .Select(g => new BugDensityItemDto(
                g.Key,
                g.Count(x => x.i.Status != IssueStatus.Closed),
                g.Count(x => x.i.Status == IssueStatus.Closed),
                g.Where(x => x.i.ClosedAt.HasValue)
                 .Average(x => (double?)(x.i.ClosedAt!.Value - x.i.OpenedAt).TotalHours)))
            .ToListAsync(ct);

        return result;
    }

    public async Task<IReadOnlyList<TeamPerformanceItemDto>> GetTeamPerformanceAsync(
        ReportScope scope, int days, CancellationToken ct)
    {
        var (all, ids) = Filter(scope);
        var since = DateTimeOffset.UtcNow.AddDays(-days);

        var result = await dbContext.Set<WorkTask>()
            .Where(t => t.Status == WorkTaskStatus.Done
                        && t.CompletedAt >= since
                        && (all || ids.Contains(t.ProjectId)))
            .Join(dbContext.Set<TaskAssignee>(),
                  t  => t.Id,
                  ta => ta.TaskId,
                  (t, ta) => new { t, ta.UserId })
            .Join(dbContext.Set<User>(),
                  x => x.UserId,
                  u => u.Id,
                  (x, u) => new { x.t, u })
            .GroupBy(x => new { x.u.Id, x.u.FullName, x.u.AvatarUrl })
            .Select(g => new TeamPerformanceItemDto(
                g.Key.Id,
                g.Key.FullName,
                g.Key.AvatarUrl,
                g.Count(),
                g.Sum(x => x.t.PlanEstimate ?? 0m)))
            .ToListAsync(ct);

        return result;
    }

    public async Task<IReadOnlyList<CriticalIssueDto>> GetCriticalIssuesAsync(
        ReportScope scope, int topN, CancellationToken ct)
    {
        var (all, ids) = Filter(scope);
        var issues = await dbContext.Set<Issue>()
            .Where(i => i.Status != IssueStatus.Closed
                        && i.Status != IssueStatus.Resolved
                        && i.Status != IssueStatus.Verified
                        && (all || ids.Contains(i.ProjectId)))
            .OrderBy(i => i.Priority == WorkTaskPriority.Critical ? 0
                        : i.Priority == WorkTaskPriority.High     ? 1
                        : i.Priority == WorkTaskPriority.Medium   ? 2 : 3)
            .ThenBy(i => i.OpenedAt)
            .Take(topN)
            .GroupJoin(dbContext.Set<User>(),
                       i => i.CurrentAssigneeUserId,
                       u => (Guid?)u.Id,
                       (i, users) => new { i, users })
            .SelectMany(
                x => x.users.DefaultIfEmpty(),
                (x, u) => new CriticalIssueDto(
                    x.i.Id,
                    x.i.IssueCode,
                    x.i.Title,
                    x.i.Priority.ToString(),
                    x.i.Severity.ToString(),
                    x.i.Status.ToString(),
                    u != null ? u.FullName : null,
                    x.i.OpenedAt,
                    x.i.DueDate))
            .ToListAsync(ct);

        return issues;
    }

    public async Task<IReadOnlyList<RecommendationItemDto>> GetRecommendationsAsync(
        ReportScope scope, int days, CancellationToken ct)
    {
        var dashboard      = await GetDashboardAsync(scope, days, ct);
        var bugDensity     = await GetBugDensityAsync(scope, days, ct);
        var criticalIssues = await GetCriticalIssuesAsync(scope, 50, ct);

        return recommendationService.GetRecommendations(dashboard, bugDensity, criticalIssues, days);
    }

    public async Task<byte[]> ExportCsvAsync(ReportScope scope, int days, CancellationToken ct)
    {
        var dashboard      = await GetDashboardAsync(scope, days, ct);
        var bugDensity     = await GetBugDensityAsync(scope, days, ct);
        var teamPerf       = await GetTeamPerformanceAsync(scope, days, ct);
        var criticalIssues = await GetCriticalIssuesAsync(scope, 50, ct);

        return await exportService.BuildCsvAsync(dashboard, bugDensity, teamPerf, criticalIssues, ct);
    }
}
