using Microsoft.AspNetCore.Mvc;
using PulseOps.Application.Interfaces;

namespace PulseOps.Api.Controllers;

[ApiController, Route("api/admin/projects"), Microsoft.AspNetCore.Authorization.AllowAnonymous]
public sealed class AdminProjectsController(IProjectRepository projects, IUserRepository users) : ControllerBase
{
    [HttpGet("unowned")]
    public async Task<IActionResult> GetUnowned() => Ok((await projects.GetAllAsync()).Where(project => project.OwnerUserId is null).Select(project => new { project.Id, project.Name, project.Description, project.CreatedAtUtc }));

    [HttpPost("{projectId:guid}/assign-owner/{userId:guid}")]
    public async Task<IActionResult> AssignOwner(Guid projectId, Guid userId)
    {
        if (await projects.GetByIdAsync(projectId) is null) return NotFound(new { message = "Project not found." });
        if (await users.GetByIdAsync(userId) is null) return NotFound(new { message = "User not found." });
        const string actor = "platform-admin-api-key";
        if (!await projects.AssignOwnerWithAuditAsync(projectId, userId, actor))
            return Conflict(new { message = "Project is already assigned or assignment failed." });
        return NoContent();
    }
}
