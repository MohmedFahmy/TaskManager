using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TaskManager.Api.Data;
using TaskManager.Api.Services;

namespace TaskManager.Tests;

public static class TestHelpers
{
    // Each test gets its own fresh in-memory database
    public static AppDbContext NewDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public static IOptions<JwtSettings> Jwt() => Options.Create(new JwtSettings
    {
        Issuer = "test", Audience = "test",
        Key = "unit-test-key-unit-test-key-unit-test-key-1234",
        AccessTokenMinutes = 5, RefreshTokenDays = 1
    });

    public static AuthService NewAuth(AppDbContext db) =>
        new(db, new TokenService(Jwt()), Jwt(), NullLogger<AuthService>.Instance);

    public static TaskService NewTasks(AppDbContext db) =>
        new(db, NullLogger<TaskService>.Instance);
}
