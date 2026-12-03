using Microsoft.EntityFrameworkCore;
using TaskManager.Api.Data;
using TaskManager.Api.DTOs;
using TaskManager.Api.Exceptions;
using TaskManager.Api.Models;

namespace TaskManager.Api.Services;

public interface ITaskService
{
    Task<PagedResult<TaskResponse>> GetAllAsync(int userId, TaskQuery query);
    Task<TaskResponse> GetByIdAsync(int userId, int id);
    Task<TaskResponse> CreateAsync(int userId, CreateTaskRequest request);
    Task<TaskResponse> UpdateAsync(int userId, int id, UpdateTaskRequest request);
    Task DeleteAsync(int userId, int id);
}

public class TaskService(AppDbContext db, ILogger<TaskService> logger) : ITaskService
{
    public async Task<PagedResult<TaskResponse>> GetAllAsync(int userId, TaskQuery q)
    {
        // Authorization: EVERY query starts by filtering on the current user's id
        IQueryable<TaskItem> query = db.Tasks.AsNoTracking().Where(t => t.UserId == userId);

        if (q.Status.HasValue) query = query.Where(t => t.Status == q.Status.Value);
        if (q.Priority.HasValue) query = query.Where(t => t.Priority == q.Priority.Value);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(t => t.Title.Contains(s) || (t.Description != null && t.Description.Contains(s)));
        }

        query = (q.SortBy.ToLowerInvariant(), q.Descending) switch
        {
            ("duedate", true) => query.OrderByDescending(t => t.DueDateUtc),
            ("duedate", false) => query.OrderBy(t => t.DueDateUtc),
            ("priority", true) => query.OrderByDescending(t => t.Priority),
            ("priority", false) => query.OrderBy(t => t.Priority),
            ("title", true) => query.OrderByDescending(t => t.Title),
            ("title", false) => query.OrderBy(t => t.Title),
            (_, true) => query.OrderByDescending(t => t.CreatedAtUtc),
            _ => query.OrderBy(t => t.CreatedAtUtc)
        };

        var total = await query.CountAsync();
        var items = await query
            .Skip((q.Page - 1) * q.PageSize)
            .Take(q.PageSize)
            .Select(t => ToResponse(t))
            .ToListAsync();

        return new PagedResult<TaskResponse>(items, q.Page, q.PageSize, total);
    }

    public async Task<TaskResponse> GetByIdAsync(int userId, int id) =>
        ToResponse(await FindOwnedAsync(userId, id, track: false));

    public async Task<TaskResponse> CreateAsync(int userId, CreateTaskRequest r)
    {
        var task = new TaskItem
        {
            UserId = userId,
            Title = r.Title.Trim(),
            Description = r.Description?.Trim(),
            Priority = r.Priority,
            DueDateUtc = r.DueDateUtc
        };
        db.Tasks.Add(task);
        await db.SaveChangesAsync();
        logger.LogInformation("User {UserId} created task {TaskId}", userId, task.Id);
        return ToResponse(task);
    }

    public async Task<TaskResponse> UpdateAsync(int userId, int id, UpdateTaskRequest r)
    {
        var task = await FindOwnedAsync(userId, id, track: true);
        task.Title = r.Title.Trim();
        task.Description = r.Description?.Trim();
        task.Status = r.Status;
        task.Priority = r.Priority;
        task.DueDateUtc = r.DueDateUtc;
        task.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        logger.LogInformation("User {UserId} updated task {TaskId}", userId, id);
        return ToResponse(task);
    }

    public async Task DeleteAsync(int userId, int id)
    {
        var task = await FindOwnedAsync(userId, id, track: true);
        db.Tasks.Remove(task);
        await db.SaveChangesAsync();
        logger.LogInformation("User {UserId} deleted task {TaskId}", userId, id);
    }

    // Returns 404 (not 403) when the task belongs to someone else, so we don't reveal it exists.
    private async Task<TaskItem> FindOwnedAsync(int userId, int id, bool track)
    {
        var query = track ? db.Tasks : db.Tasks.AsNoTracking();
        return await query.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId)
               ?? throw new NotFoundException($"Task {id} was not found.");
    }

    private static TaskResponse ToResponse(TaskItem t) =>
        new(t.Id, t.Title, t.Description, t.Status, t.Priority, t.DueDateUtc, t.CreatedAtUtc, t.UpdatedAtUtc);
}
