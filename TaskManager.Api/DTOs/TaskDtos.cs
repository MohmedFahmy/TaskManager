using TaskManager.Api.Models;

namespace TaskManager.Api.DTOs;

public record CreateTaskRequest(string Title, string? Description, TaskPriority Priority, DateTime? DueDateUtc);

public record UpdateTaskRequest(string Title, string? Description, TaskItemStatus Status,
                                TaskPriority Priority, DateTime? DueDateUtc);

public record TaskResponse(int Id, string Title, string? Description, TaskItemStatus Status,
                           TaskPriority Priority, DateTime? DueDateUtc, DateTime CreatedAtUtc, DateTime? UpdatedAtUtc);

public class TaskQuery
{
    public TaskItemStatus? Status { get; set; }
    public TaskPriority? Priority { get; set; }
    public string? Search { get; set; }
    // allowed: createdAt, dueDate, priority, title
    public string SortBy { get; set; } = "createdAt";
    public bool Descending { get; set; } = true;
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}
