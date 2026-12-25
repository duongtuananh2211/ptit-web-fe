using HorusVis.Business.Models.Reports;
using HorusVis.Business.Services;
using HorusVis.Data.Enums;
using HorusVis.Data.Horusvis.Entities;
using HorusVis.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HorusVis.Business.Tests;

public class ReportTrendTests
{
    private static HorusVisDbContext CreateContext() => new(
        new DbContextOptionsBuilder<HorusVisDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static ReportsService CreateSut(HorusVisDbContext db)
        => new(db, new RecommendationService(), new ReportExportService());

    private static WorkTask CreateDoneTask(int completedDaysAgo, decimal points) => new()
    {
        Id = Guid.NewGuid(), ProjectId = Guid.NewGuid(), Title = "Task", Priority = WorkTaskPriority.Low,
        Status = WorkTaskStatus.Done, PlanEstimate = points, CreatedByUserId = Guid.NewGuid(),
        CreatedAt = DateTimeOffset.UtcNow.AddDays(-100), CompletedAt = DateTimeOffset.UtcNow.AddDays(-completedDaysAgo),
    };

    private static Issue CreateIssue(string code, int openedDaysAgo, int? closedDaysAgo = null) => new()
    {
        Id = Guid.NewGuid(), ProjectId = Guid.NewGuid(), IssueCode = code, Title = code, Summary = code,
        Severity = IssueSeverity.Minor, Priority = WorkTaskPriority.Low,
        Status = closedDaysAgo is null ? IssueStatus.Open : IssueStatus.Closed,
        WorkflowStage = IssueWorkflowStage.Triage, ReporterUserId = Guid.NewGuid(),
        OpenedAt = DateTimeOffset.UtcNow.AddDays(-openedDaysAgo),
        ClosedAt = closedDaysAgo is null ? null : DateTimeOffset.UtcNow.AddDays(-closedDaysAgo.Value),
    };

    [Fact]
    public async Task Trends_ComparePeriodWithTheOneBefore()
    {
        await using var db = CreateContext();
        db.AddRange(
            CreateDoneTask(completedDaysAgo: 5, points: 6),
            CreateDoneTask(completedDaysAgo: 40, points: 4),
            CreateIssue("ISS-001", openedDaysAgo: 50),
            CreateIssue("ISS-002", openedDaysAgo: 50),
            CreateIssue("ISS-003", openedDaysAgo: 10));
        await db.SaveChangesAsync();

        var dashboard = await CreateSut(db).GetDashboardAsync(new ReportScope(null), 30, default);

        Assert.Equal(50, dashboard.TaskVelocityTrend!.Value, 3);
        Assert.Equal(50, dashboard.TotalActiveBugsTrend!.Value, 3); // 3 now, 2 when the period began
        Assert.Null(dashboard.CriticalPriorityTrend);
        Assert.Null(dashboard.AvgTimeToCloseTrend);
    }

    [Theory]
    [InlineData(7, 0)]
    [InlineData(30, 6)]
    [InlineData(90, 10)]
    public async Task Velocity_FollowsSelectedPeriod(int days, int expected)
    {
        await using var db = CreateContext();
        db.AddRange(CreateDoneTask(completedDaysAgo: 10, points: 6), CreateDoneTask(completedDaysAgo: 40, points: 4));
        await db.SaveChangesAsync();

        var dashboard = await CreateSut(db).GetDashboardAsync(new ReportScope(null), days, default);

        Assert.Equal(expected, dashboard.TaskVelocityPoints);
    }
}
