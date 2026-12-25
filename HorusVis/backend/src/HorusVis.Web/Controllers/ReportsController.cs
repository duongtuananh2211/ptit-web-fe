using System.Security.Claims;
using HorusVis.Business.Contracts;
using HorusVis.Business.Models.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HorusVis.Web.Controllers;

[ApiController]
[Authorize]
[Route("api/reports")]
public sealed class ReportsController(
    IReportsService reports,
    IRecommendationService recommendations,
    IReportExportService export) : ControllerBase
{
    /// <summary>Projects the caller can filter reports by.</summary>
    [HttpGet("projects")]
    public async Task<ActionResult<IReadOnlyList<ReportProjectDto>>> GetProjects(CancellationToken ct)
    {
        if (await ResolveScopeAsync(null, ct) is not { } scope)
            return Forbid();

        return Ok(await reports.GetProjectsAsync(scope, ct));
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<ReportDashboardDto>> GetDashboard(
        [FromQuery] Guid? projectId, [FromQuery] int days = 30, CancellationToken ct = default)
    {
        if (days < 1 || days > 365)
            return ValidationProblem("days must be between 1 and 365.");

        if (await ResolveScopeAsync(projectId, ct) is not { } scope)
            return Forbid();

        var result = await reports.GetDashboardAsync(scope, days, ct);
        return Ok(result);
    }

    [HttpGet("bug-density")]
    public async Task<ActionResult<IReadOnlyList<BugDensityItemDto>>> GetBugDensity(
        [FromQuery] Guid? projectId, [FromQuery] int days = 30, CancellationToken ct = default)
    {
        if (days < 1 || days > 365)
            return ValidationProblem("days must be between 1 and 365.");

        if (await ResolveScopeAsync(projectId, ct) is not { } scope)
            return Forbid();

        var result = await reports.GetBugDensityAsync(scope, days, ct);
        return Ok(result);
    }

    [HttpGet("team-performance")]
    public async Task<ActionResult<IReadOnlyList<TeamPerformanceItemDto>>> GetTeamPerformance(
        [FromQuery] Guid? projectId, [FromQuery] int days = 30, CancellationToken ct = default)
    {
        if (days < 1 || days > 365)
            return ValidationProblem("days must be between 1 and 365.");

        if (await ResolveScopeAsync(projectId, ct) is not { } scope)
            return Forbid();

        var result = await reports.GetTeamPerformanceAsync(scope, days, ct);
        return Ok(result);
    }

    [HttpGet("critical-issues")]
    public async Task<ActionResult<IReadOnlyList<CriticalIssueDto>>> GetCriticalIssues(
        [FromQuery] Guid? projectId, [FromQuery] int topN = 10, CancellationToken ct = default)
    {
        if (topN < 1 || topN > 50)
            return ValidationProblem("topN must be between 1 and 50.");

        if (await ResolveScopeAsync(projectId, ct) is not { } scope)
            return Forbid();

        var result = await reports.GetCriticalIssuesAsync(scope, topN, ct);
        return Ok(result);
    }

    [HttpGet("recommendations")]
    public async Task<ActionResult<IReadOnlyList<RecommendationItemDto>>> GetRecommendations(
        [FromQuery] Guid? projectId, [FromQuery] int days = 30, CancellationToken ct = default)
    {
        if (days < 1 || days > 365)
            return ValidationProblem("days must be between 1 and 365.");

        if (await ResolveScopeAsync(projectId, ct) is not { } scope)
            return Forbid();

        var dashboard      = await reports.GetDashboardAsync(scope, days, ct);
        var bugDensity     = await reports.GetBugDensityAsync(scope, days, ct);
        var criticalIssues = await reports.GetCriticalIssuesAsync(scope, 50, ct);
        var result         = recommendations.GetRecommendations(dashboard, bugDensity, criticalIssues, days);
        return Ok(result);
    }

    [HttpPost("export")]
    public async Task<IActionResult> Export(
        [FromQuery] string format = "csv", [FromQuery] Guid? projectId = null,
        [FromQuery] int days = 30, CancellationToken ct = default)
    {
        if (!string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
            return ValidationProblem("Only format=csv is supported.");

        if (days < 1 || days > 365)
            return ValidationProblem("days must be between 1 and 365.");

        if (await ResolveScopeAsync(projectId, ct) is not { } scope)
            return Forbid();

        var dashboard      = await reports.GetDashboardAsync(scope, days, ct);
        var bugDensity     = await reports.GetBugDensityAsync(scope, days, ct);
        var teamPerf       = await reports.GetTeamPerformanceAsync(scope, days, ct);
        var criticalIssues = await reports.GetCriticalIssuesAsync(scope, 50, ct);

        var bytes    = await export.BuildCsvAsync(dashboard, bugDensity, teamPerf, criticalIssues, ct);
        var fileName = FormattableString.Invariant($"report_{DateTime.UtcNow:yyyy-MM-dd}_{days}d.csv");
        return File(bytes, "text/csv", fileName);
    }

    // Null when the caller may not see the requested project.
    private async Task<ReportScope?> ResolveScopeAsync(Guid? projectId, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var callerId))
            return null;

        try
        {
            return await reports.ResolveScopeAsync(projectId, callerId, User.IsInRole("admin"), ct);
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
