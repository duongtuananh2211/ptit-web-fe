using System.Text;
using HorusVis.Business.Models.Projects;
using HorusVis.Business.Models.Reports;
using HorusVis.Business.Services;
using HorusVis.Data.Enums;
using HorusVis.Data.Horusvis.Entities;
using HorusVis.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HorusVis.Business.Tests;

public class ReportAndIssueFixTests
{
    private static HorusVisDbContext CreateContext() => new(
        new DbContextOptionsBuilder<HorusVisDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static ReportsService CreateReports(HorusVisDbContext db)
        => new(db, new RecommendationService(), new ReportExportService());

    private static Issue CreateIssue(string code, Guid? projectId = null, Guid? taskId = null, DateTimeOffset? closedAt = null) => new()
    {
        Id = Guid.NewGuid(),
        ProjectId = projectId ?? Guid.NewGuid(),
        TaskId = taskId,
        IssueCode = code,
        Title = "Bug",
        Summary = "Bug",
        Severity = IssueSeverity.Minor,
        Priority = WorkTaskPriority.Low,
        Status = closedAt is null ? IssueStatus.Open : IssueStatus.Closed,
        WorkflowStage = IssueWorkflowStage.Triage,
        ReporterUserId = Guid.NewGuid(),
        OpenedAt = DateTimeOffset.UtcNow.AddDays(-100),
        ClosedAt = closedAt,
    };

    private static WorkTask CreateTask(Guid? featureAreaId = null) => new()
    {
        Id = Guid.NewGuid(),
        ProjectId = Guid.NewGuid(),
        FeatureAreaId = featureAreaId,
        Title = "Task",
        Priority = WorkTaskPriority.Low,
        Status = WorkTaskStatus.ToDo,
        PlanEstimate = 5,
        CreatedByUserId = Guid.NewGuid(),
        CreatedAt = DateTimeOffset.UtcNow.AddDays(-100),
    };

    [Theory]
    [InlineData(new string[0], "ISS-001")]
    [InlineData(new[] { "ISS-007" }, "ISS-008")]
    [InlineData(new[] { "ISS-999", "ISS-1000" }, "ISS-1001")]
    public async Task NextIssueCode_IsUniqueAcrossProjects(string[] existing, string expected)
    {
        await using var db = CreateContext();
        db.AddRange(existing.Select(code => CreateIssue(code)));
        await db.SaveChangesAsync();

        var issue = await new IssuesService(db).CreateIssueAsync(Guid.NewGuid(), "t", "s", "Minor", "Low", Guid.NewGuid());

        Assert.Equal(expected, issue.IssueCode);
    }

    [Theory]
    [InlineData(30, 1)]
    [InlineData(90, 2)]
    public async Task BugDensity_CountsOnlyIssuesClosedWithinPeriod(int days, int expectedResolved)
    {
        await using var db = CreateContext();
        var area = new FeatureArea { Id = Guid.NewGuid(), ProjectId = Guid.NewGuid(), AreaCode = "A", AreaName = "Area" };
        var task = CreateTask(area.Id);
        db.AddRange(area, task,
            CreateIssue("ISS-001", taskId: task.Id),
            CreateIssue("ISS-002", taskId: task.Id, closedAt: DateTimeOffset.UtcNow.AddDays(-10)),
            CreateIssue("ISS-003", taskId: task.Id, closedAt: DateTimeOffset.UtcNow.AddDays(-60)));
        await db.SaveChangesAsync();

        var item = Assert.Single(await CreateReports(db).GetBugDensityAsync(new ReportScope(null), days, default));

        Assert.Equal(1, item.OpenCount);
        Assert.Equal(expectedResolved, item.ResolvedCount);
    }

    [Fact]
    public async Task CompletedAt_IsSetOnDone_KeptOnEdit_AndClearedOnReopen()
    {
        await using var db = CreateContext();
        var task = CreateTask();
        db.Add(task);
        await db.SaveChangesAsync();
        var sut = new TasksService(db);

        await sut.UpdateTaskAsync(task.Id, "Task", null, "Done", "Low");
        var completedAt = task.CompletedAt;
        Assert.NotNull(completedAt);

        await sut.UpdateTaskAsync(task.Id, "Renamed", null, "Done", "Low");
        Assert.Equal(completedAt, task.CompletedAt);

        await sut.UpdateTaskAsync(task.Id, "Renamed", null, "Working", "Low");
        Assert.Null(task.CompletedAt);
    }

    [Fact]
    public async Task Velocity_UsesCompletionDate_NotLastEdit()
    {
        await using var db = CreateContext();
        var task = CreateTask();
        task.Status = WorkTaskStatus.Done;
        task.CompletedAt = DateTimeOffset.UtcNow.AddDays(-60);
        task.UpdatedAt = DateTimeOffset.UtcNow;
        db.Add(task);
        await db.SaveChangesAsync();

        var dashboard = await CreateReports(db).GetDashboardAsync(new ReportScope(null), 30, default);

        Assert.Equal(0, dashboard.TaskVelocityPoints);
    }

    [Fact]
    public async Task ProjectList_ReturnsDescription()
    {
        await using var db = CreateContext();
        var role = new Role { Id = Guid.NewGuid(), RoleCode = "user", RoleName = "User" };
        var owner = new User
        {
            Id = Guid.NewGuid(), Username = "owner", Email = "owner@example.com", PasswordHash = "x",
            FullName = "Owner", RoleId = role.Id, Status = UserStatus.Active, CreatedAt = DateTimeOffset.UtcNow,
        };
        db.AddRange(role, owner, new Project
        {
            Id = Guid.NewGuid(), ProjectKey = "KEY", ProjectName = "Name", Description = "What it does",
            OwnerUserId = owner.Id, Status = ProjectStatus.Active, CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();

        var list = await new ProjectsService(db).GetProjectsAsync(new ProjectListFilter(), owner.Id);

        Assert.Equal("What it does", Assert.Single(list.Items).Description);
    }

    [Fact]
    public async Task Csv_StartsWithUtf8ByteOrderMark()
    {
        var bytes = await new ReportExportService().BuildCsvAsync(
            new ReportDashboardDto(0, null, 0, 0, null, null, null, null), [], [], [], default);

        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
    }
}
