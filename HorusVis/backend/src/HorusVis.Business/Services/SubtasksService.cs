using HorusVis.Business.Contracts;
using HorusVis.Data.Enums;
using HorusVis.Data.Horusvis.Entities;
using HorusVis.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HorusVis.Business.Services;

public sealed class SubtasksService(HorusVisDbContext dbContext, ITasksService tasksService) : ISubtasksService
{
    public async Task<Subtask> CreateTaskSubtaskAsync(
        Guid taskId,
        string title,
        string? description,
        decimal estimateHours,
        decimal toDoHours,
        Guid? ownerUserId = null,
        DateOnly? dueDate = null,
        CancellationToken ct = default)
    {
        if (!await dbContext.Set<WorkTask>().AnyAsync(t => t.Id == taskId, ct))
            throw new KeyNotFoundException("Task not found");

        title = await ValidateAsync(title, estimateHours, toDoHours, 0, ownerUserId, ct);
        var subtaskCode = await GetNextSubtaskCodeAsync(ct);

        var subtask = new Subtask
        {
            Id = Guid.NewGuid(),
            TaskId = taskId,
            SubtaskCode = subtaskCode,
            Title = title,
            Description = description,
            State = SubtaskState.Todo,
            OwnerUserId = ownerUserId,
            EstimateHours = estimateHours,
            ToDoHours = toDoHours,
            ActualHours = 0,
            DueDate = dueDate,
            CreatedAt = DateTimeOffset.UtcNow
        };

        dbContext.Set<Subtask>().Add(subtask);
        await dbContext.SaveChangesAsync(ct);

        // Recalculate task progress
        await tasksService.RecalculateTaskProgressAsync(taskId, ct);

        return subtask;
    }

    public async Task<Subtask> CreateIssueSubtaskAsync(
        Guid issueId,
        string title,
        string? description,
        decimal estimateHours,
        decimal toDoHours,
        Guid? ownerUserId = null,
        DateOnly? dueDate = null,
        CancellationToken ct = default)
    {
        if (!await dbContext.Set<Issue>().AnyAsync(i => i.Id == issueId, ct))
            throw new KeyNotFoundException("Issue not found");

        title = await ValidateAsync(title, estimateHours, toDoHours, 0, ownerUserId, ct);
        var subtaskCode = await GetNextSubtaskCodeAsync(ct);

        var subtask = new Subtask
        {
            Id = Guid.NewGuid(),
            IssueId = issueId,
            SubtaskCode = subtaskCode,
            Title = title,
            Description = description,
            State = SubtaskState.Todo,
            OwnerUserId = ownerUserId,
            EstimateHours = estimateHours,
            ToDoHours = toDoHours,
            ActualHours = 0,
            DueDate = dueDate,
            CreatedAt = DateTimeOffset.UtcNow
        };

        dbContext.Set<Subtask>().Add(subtask);
        await dbContext.SaveChangesAsync(ct);

        return subtask;
    }

    public async Task<Subtask> UpdateSubtaskAsync(
        Guid subtaskId,
        string title,
        string? description,
        string state,
        decimal estimateHours,
        decimal toDoHours,
        decimal actualHours,
        Guid? ownerUserId = null,
        DateOnly? dueDate = null,
        CancellationToken ct = default)
    {
        var subtask = await dbContext.Set<Subtask>()
            .FirstOrDefaultAsync(s => s.Id == subtaskId, ct)
            ?? throw new KeyNotFoundException("Subtask not found");

        // Matched by name only: Enum.TryParse would also accept any number, such as "99".
        var stateName = Enum.GetNames<SubtaskState>()
            .FirstOrDefault(name => string.Equals(name, state, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Invalid state: {state}");
        var stateEnum = Enum.Parse<SubtaskState>(stateName);

        title = await ValidateAsync(title, estimateHours, toDoHours, actualHours, ownerUserId, ct);

        subtask.Title = title;
        subtask.Description = description;
        subtask.State = stateEnum;
        subtask.EstimateHours = estimateHours;
        subtask.ToDoHours = toDoHours;
        subtask.ActualHours = actualHours;
        subtask.OwnerUserId = ownerUserId;
        subtask.DueDate = dueDate;
        subtask.UpdatedAt = DateTimeOffset.UtcNow;

        dbContext.Set<Subtask>().Update(subtask);
        await dbContext.SaveChangesAsync(ct);

        // Recalculate parent task/issue progress
        if (subtask.TaskId.HasValue)
        {
            await tasksService.RecalculateTaskProgressAsync(subtask.TaskId.Value, ct);
        }

        return subtask;
    }

    public async Task DeleteSubtaskAsync(Guid subtaskId, CancellationToken ct = default)
    {
        var subtask = await dbContext.Set<Subtask>()
            .FirstOrDefaultAsync(s => s.Id == subtaskId, ct)
            ?? throw new KeyNotFoundException("Subtask not found");

        dbContext.Set<Subtask>().Remove(subtask);
        await dbContext.SaveChangesAsync(ct);

        if (subtask.TaskId.HasValue)
        {
            await tasksService.RecalculateTaskProgressAsync(subtask.TaskId.Value, ct);
        }
    }

    public async Task<string> GetNextSubtaskCodeAsync(CancellationToken ct = default)
    {
        // A sequence gives concurrent requests different numbers.
        if (dbContext.Database.IsRelational())
        {
            var next = await dbContext.Database
                .SqlQueryRaw<long>("SELECT nextval('horusvis.\"SubtaskCodeSeq\"') AS \"Value\"")
                .ToListAsync(ct);
            return $"ST-{next[0]:D3}";
        }

        // The in-memory provider has no sequences. Compared numerically: as text,
        // "ST-999" would sort after "ST-1000".
        var codes = await dbContext.Set<Subtask>().Select(s => s.SubtaskCode).ToListAsync(ct);
        var last = codes.Select(code => int.Parse(code.Split('-')[1])).DefaultIfEmpty(0).Max();
        return $"ST-{last + 1:D3}";
    }

    // Returns the trimmed title.
    private async Task<string> ValidateAsync(
        string title,
        decimal estimateHours,
        decimal toDoHours,
        decimal actualHours,
        Guid? ownerUserId,
        CancellationToken ct)
    {
        title = title.Trim();
        if (title.Length is 0 or > 200)
            throw new ArgumentException("Title is required and must be at most 200 characters.");

        // The upper bound is the largest value numeric(10,2) holds.
        if (new[] { estimateHours, toDoHours, actualHours }.Any(h => h < 0 || h > 99_999_999.99m))
            throw new ArgumentException("Hours must be between 0 and 99999999.99.");

        if (ownerUserId is { } ownerId && !await dbContext.Set<User>().AnyAsync(u => u.Id == ownerId, ct))
            throw new ArgumentException("Owner not found.");

        return title;
    }
}
