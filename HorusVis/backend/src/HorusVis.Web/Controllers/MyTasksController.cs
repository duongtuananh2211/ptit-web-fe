using HorusVis.Business.Contracts;
using HorusVis.Data.Horusvis.Entities;
using HorusVis.Web.Contracts.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace HorusVis.Web.Controllers;

[ApiController]
[Authorize]
[Route("api/my-tasks")]
public sealed class MyTasksController(IMyTasksService myTasksService) : ControllerBase
{
    /// <summary>
    /// Get my board with tasks grouped by status (To Do, Working, Stuck, Done)
    /// </summary>
    [HttpGet("board")]
    public async Task<ActionResult<MyBoardResponse>> GetMyBoard([FromQuery] Guid? sprintId, CancellationToken ct)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(userId, out var userIdGuid))
            return Unauthorized();

        var (todoTasks, workingTasks, stuckTasks, doneTasks) = 
            await myTasksService.GetMyBoardAsync(userIdGuid, ct, sprintId);

        var assigneeIds = await myTasksService.GetPrimaryAssigneeIdsAsync(
            [.. todoTasks.Concat(workingTasks).Concat(stuckTasks).Concat(doneTasks).Select(t => t.Id)], ct);
        TaskResponse Map(WorkTask task) => MapToResponse(task) with
        {
            AssigneeUserId = assigneeIds.TryGetValue(task.Id, out var assigneeId) ? assigneeId : null,
            ProjectName = task.Project?.ProjectName,
            FeatureArea = task.FeatureArea is { } area
                ? new FeatureAreaResponse(area.Id, area.AreaCode, area.AreaName, area.ColorHex)
                : null,
        };

        var response = new MyBoardResponse(
            todoTasks.ConvertAll(Map),
            workingTasks.ConvertAll(Map),
            stuckTasks.ConvertAll(Map),
            doneTasks.ConvertAll(Map)
        );

        return Ok(response);
    }

    private static TaskResponse MapToResponse(WorkTask task) => new(
        task.Id,
        task.ProjectId,
        task.Title,
        task.Description,
        task.Priority.ToString(),
        task.Status.ToString(),
        task.BlockedNote,
        task.ProgressPercent,
        task.PlanEstimate,
        task.StartDate,
        task.DueDate,
        task.CreatedByUserId,
        task.CreatedAt,
        task.UpdatedAt,
        null
    );
}
