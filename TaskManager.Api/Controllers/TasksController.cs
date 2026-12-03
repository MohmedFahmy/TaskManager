using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskManager.Api.DTOs;
using TaskManager.Api.Services;

namespace TaskManager.Api.Controllers;

[ApiController]
[Authorize] // every endpoint here needs a valid JWT
[Route("api/tasks")]
public class TasksController(ITaskService tasks) : ControllerBase
{
    // The user id comes from the signed token, never from the request body or URL
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<ActionResult<PagedResult<TaskResponse>>> GetAll([FromQuery] TaskQuery query) =>
        Ok(await tasks.GetAllAsync(UserId, query));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TaskResponse>> GetById(int id) =>
        Ok(await tasks.GetByIdAsync(UserId, id));

    [HttpPost]
    public async Task<ActionResult<TaskResponse>> Create(CreateTaskRequest request)
    {
        var created = await tasks.CreateAsync(UserId, request);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TaskResponse>> Update(int id, UpdateTaskRequest request) =>
        Ok(await tasks.UpdateAsync(UserId, id, request));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await tasks.DeleteAsync(UserId, id);
        return NoContent();
    }
}
