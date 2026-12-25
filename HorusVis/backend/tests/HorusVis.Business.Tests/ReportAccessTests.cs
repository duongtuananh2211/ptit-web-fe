using HorusVis.Business.Models.Reports;
using HorusVis.Business.Services;
using HorusVis.Data.Enums;
using HorusVis.Data.Horusvis.Entities;
using HorusVis.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HorusVis.Business.Tests;

public class ReportAccessTests
{
    private static readonly Guid Member = Guid.NewGuid();
    private static readonly Guid MyProject = Guid.NewGuid();
    private static readonly Guid OtherProject = Guid.NewGuid();

    private static async Task<HorusVisDbContext> CreateContextAsync()
    {
        var db = new HorusVisDbContext(new DbContextOptionsBuilder<HorusVisDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
        db.AddRange(
            CreateProject(MyProject, "MINE"),
            CreateProject(OtherProject, "OTHER"),
            new ProjectMember
            {
                Id = Guid.NewGuid(), ProjectId = MyProject, UserId = Member, ProjectRole = "Member",
                MemberStatus = MemberStatus.Active, JoinedAt = DateTimeOffset.UtcNow,
            },
            CreateIssue(MyProject, "ISS-001", IssueStatus.Open),
            CreateIssue(MyProject, "ISS-002", IssueStatus.Resolved),
            CreateIssue(MyProject, "ISS-003", IssueStatus.Verified),
            CreateIssue(OtherProject, "ISS-004", IssueStatus.Open));
        await db.SaveChangesAsync();
        return db;
    }

    private static Project CreateProject(Guid id, string key) => new()
    {
        Id = id, ProjectKey = key, ProjectName = key, OwnerUserId = Guid.NewGuid(),
        Status = ProjectStatus.Active, CreatedAt = DateTimeOffset.UtcNow,
    };

    private static Issue CreateIssue(Guid projectId, string code, IssueStatus status) => new()
    {
        Id = Guid.NewGuid(), ProjectId = projectId, IssueCode = code, Title = code, Summary = code,
        Severity = IssueSeverity.Minor, Priority = WorkTaskPriority.Low, Status = status,
        WorkflowStage = IssueWorkflowStage.Triage, ReporterUserId = Member, OpenedAt = DateTimeOffset.UtcNow,
    };

    private static ReportsService CreateSut(HorusVisDbContext db)
        => new(db, new RecommendationService(), new ReportExportService());

    [Fact]
    public async Task Member_SeesOnlyOwnProjects()
    {
        await using var db = await CreateContextAsync();
        var sut = CreateSut(db);

        var scope = await sut.ResolveScopeAsync(null, Member, isAdmin: false, default);

        Assert.Equal(3, (await sut.GetDashboardAsync(scope, 30, default)).TotalActiveBugs);
    }

    [Fact]
    public async Task Member_CannotRequestAnotherProject()
    {
        await using var db = await CreateContextAsync();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => CreateSut(db).ResolveScopeAsync(OtherProject, Member, isAdmin: false, default));
    }

    [Fact]
    public async Task UserWithoutProjects_SeesNothing()
    {
        await using var db = await CreateContextAsync();
        var sut = CreateSut(db);

        var scope = await sut.ResolveScopeAsync(null, Guid.NewGuid(), isAdmin: false, default);

        Assert.Equal(0, (await sut.GetDashboardAsync(scope, 30, default)).TotalActiveBugs);
    }

    [Fact]
    public async Task Admin_SeesEveryProject()
    {
        await using var db = await CreateContextAsync();
        var sut = CreateSut(db);

        var scope = await sut.ResolveScopeAsync(null, Guid.NewGuid(), isAdmin: true, default);

        Assert.Equal(4, (await sut.GetDashboardAsync(scope, 30, default)).TotalActiveBugs);
    }

    [Fact]
    public async Task TopCriticalIssues_LeaveOutResolvedAndVerified()
    {
        await using var db = await CreateContextAsync();

        var issues = await CreateSut(db).GetCriticalIssuesAsync(new ReportScope([MyProject]), 10, default);

        Assert.Equal("ISS-001", Assert.Single(issues).IssueCode);
    }
}
