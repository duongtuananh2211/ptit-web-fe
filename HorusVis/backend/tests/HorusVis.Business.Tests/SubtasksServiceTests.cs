using HorusVis.Business.Services;
using HorusVis.Data.Enums;
using HorusVis.Data.Horusvis.Entities;
using HorusVis.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HorusVis.Business.Tests;

public class SubtasksServiceTests
{
    private static HorusVisDbContext NewDb() => new(new DbContextOptionsBuilder<HorusVisDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options);

    private static async Task<Guid> AddTaskAsync(HorusVisDbContext db)
    {
        var task = new WorkTask
        {
            Id = Guid.NewGuid(), ProjectId = Guid.NewGuid(), Title = "t", Status = WorkTaskStatus.ToDo,
            Priority = WorkTaskPriority.Low, CreatedByUserId = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Add(task);
        await db.SaveChangesAsync();
        return task.Id;
    }

    [Fact]
    public async Task Code_ContinuesPast999()
    {
        await using var db = NewDb();
        var taskId = await AddTaskAsync(db);
        var service = new SubtasksService(db, new TasksService(db));
        var first = await service.CreateTaskSubtaskAsync(taskId, "a", null, 1, 1);
        first.SubtaskCode = "ST-999";
        await db.SaveChangesAsync();

        Assert.Equal("ST-1000", (await service.CreateTaskSubtaskAsync(taskId, "b", null, 1, 1)).SubtaskCode);
        Assert.Equal("ST-1001", (await service.CreateTaskSubtaskAsync(taskId, "c", null, 1, 1)).SubtaskCode);
    }

    [Theory]
    [InlineData("a", "99", 1)]
    [InlineData("a", "Bogus", 1)]
    [InlineData("a", "Todo", -1)]
    [InlineData(" ", "Todo", 1)]
    public async Task Update_RejectsInvalidInput(string title, string state, int hours)
    {
        await using var db = NewDb();
        var service = new SubtasksService(db, new TasksService(db));
        var subtask = await service.CreateTaskSubtaskAsync(await AddTaskAsync(db), "a", null, 1, 1);

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.UpdateSubtaskAsync(subtask.Id, title, null, state, hours, 1, 0));
    }

    [Fact]
    public async Task Delete_RecalculatesTaskProgress()
    {
        await using var db = NewDb();
        var taskId = await AddTaskAsync(db);
        var service = new SubtasksService(db, new TasksService(db));
        var done = await service.CreateTaskSubtaskAsync(taskId, "a", null, 10, 10);
        var open = await service.CreateTaskSubtaskAsync(taskId, "b", null, 10, 10);
        await service.UpdateSubtaskAsync(done.Id, "a", null, "completed", 10, 0, 10);

        await service.DeleteSubtaskAsync(open.Id);

        Assert.Equal(100, (await db.Set<WorkTask>().SingleAsync()).ProgressPercent);
    }
}
