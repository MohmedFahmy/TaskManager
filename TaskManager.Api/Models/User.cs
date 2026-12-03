namespace TaskManager.Api.Models;

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    // Navigation properties: one user has many tasks and many refresh tokens
    public List<TaskItem> Tasks { get; set; } = new();
    public List<RefreshToken> RefreshTokens { get; set; } = new();
}
