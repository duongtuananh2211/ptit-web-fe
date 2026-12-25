using HorusVis.Business.Services;
using HorusVis.Data.Enums;
using HorusVis.Data.Horusvis.Entities;
using HorusVis.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HorusVis.Business.Tests;

public class MyBoardTests
{
    private static readonly Guid Me = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    [Fact]
    public async Task Board_ListsMyTasksOfTheSelectedSprint_InEveryStatus()
    {
        await using var db = new HorusVisDbContext(new DbContextOptionsBuilder<HorusVisDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
        var project = new Project
        {
            Id = Guid.NewGuid(), ProjectKey = "KEY", ProjectName = "Name", OwnerUserId = Other,
            Status = ProjectStatus.Active, CreatedAt = DateTimeOffset.UtcNow,
        };
        var sprint = Guid.NewGuid();
        db.Add(project);

        void Add(string title, WorkTaskStatus status, Guid creator, Guid? assignee, Guid sprintId)
        {
            var id = Guid.NewGuid();
            db.Add(new WorkTask
            {
                Id = id, ProjectId = project.Id, SprintId = sprintId, Title = title, Status = status,
                Priority = WorkTaskPriority.Low, CreatedByUserId = creator, CreatedAt = DateTimeOffset.UtcNow,
            });
            if (assignee is { } userId)
                db.Add(new TaskAssignee
                {
                    Id = Guid.NewGuid(), TaskId = id, UserId = userId,
                    AssignmentType = AssignmentType.Primary, AssignedAt = DateTimeOffset.UtcNow,
                });
        }

        Add("todo", WorkTaskStatus.ToDo, Other, Me, sprint);
        Add("working", WorkTaskStatus.Working, Other, Me, sprint);
        Add("stuck", WorkTaskStatus.Stuck, Me, Me, sprint);
        Add("done", WorkTaskStatus.Done, Me, null, sprint);
        Add("given to someone else", WorkTaskStatus.ToDo, Me, Other, sprint);
        Add("other sprint", WorkTaskStatus.ToDo, Me, Me, Guid.NewGuid());
        await db.SaveChangesAsync();

        var (todo, working, stuck, done) = await new TasksService(db).GetMyBoardAsync(Me, default, sprint);

        Assert.Equal("todo", Assert.Single(todo).Title);
        Assert.Equal("working", Assert.Single(working).Title);
        Assert.Equal("stuck", Assert.Single(stuck).Title);
        Assert.Equal("done", Assert.Single(done).Title);
    }
}
