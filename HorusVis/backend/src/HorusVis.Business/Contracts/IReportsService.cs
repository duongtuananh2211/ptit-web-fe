using HorusVis.Business.Models.Reports;

namespace HorusVis.Business.Contracts;

public interface IReportsService
{
    /// <exception cref="UnauthorizedAccessException">The caller asked for a project they are not on.</exception>
    Task<ReportScope> ResolveScopeAsync(Guid? projectId, Guid callerId, bool isAdmin, CancellationToken ct);

    Task<ReportDashboardDto>                    GetDashboardAsync(ReportScope scope, int days, CancellationToken ct);
    Task<IReadOnlyList<ReportProjectDto>>       GetProjectsAsync(ReportScope scope, CancellationToken ct);
    Task<IReadOnlyList<BugDensityItemDto>>      GetBugDensityAsync(ReportScope scope, int days, CancellationToken ct);
    Task<IReadOnlyList<TeamPerformanceItemDto>> GetTeamPerformanceAsync(ReportScope scope, int days, CancellationToken ct);
    Task<IReadOnlyList<CriticalIssueDto>>       GetCriticalIssuesAsync(ReportScope scope, int topN, CancellationToken ct);
    Task<IReadOnlyList<RecommendationItemDto>>  GetRecommendationsAsync(ReportScope scope, int days, CancellationToken ct);
    Task<byte[]>                                ExportCsvAsync(ReportScope scope, int days, CancellationToken ct);
}
