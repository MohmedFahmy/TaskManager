using TaskManager.Api.DTOs;
using TaskManager.Api.Exceptions;
using TaskManager.Api.Models;
using TaskManager.Api.Validators;

namespace TaskManager.Tests;

public class TaskServiceTests
{
    private static async Task<(Api.Data.AppDbContext db, int userA, int userB)> SeedAsync()
    {
        var db = TestHelpers.NewDb();
        var auth = TestHelpers.NewAuth(db);
        await auth.RegisterAsync(new RegisterRequest("a@x.com", "A", "Passw0rdOK"));
        await auth.RegisterAsync(new RegisterRequest("b@x.com", "B", "Passw0rdOK"));
        return (db, db.Users.Single(u => u.Email == "a@x.com").Id, db.Users.Single(u => u.Email == "b@x.com").Id);
    }

    [Fact]
    public async Task Create_And_Get_Returns_The_Task()
    {
        var (db, a, _) = await SeedAsync();
        var svc = TestHelpers.NewTasks(db);
        var created = await svc.CreateAsync(a, new CreateTaskRequest("Write tests", "desc", TaskPriority.High, null));
        var fetched = await svc.GetByIdAsync(a, created.Id);
        Assert.Equal("Write tests", fetched.Title);
        Assert.Equal(TaskItemStatus.Todo, fetched.Status);
    }

    [Fact]
    public async Task User_Cannot_See_Or_Change_Another_Users_Task()
    {
        var (db, a, b) = await SeedAsync();
        var svc = TestHelpers.NewTasks(db);
        var task = await svc.CreateAsync(a, new CreateTaskRequest("Secret", null, TaskPriority.Low, null));

        await Assert.ThrowsAsync<NotFoundException>(() => svc.GetByIdAsync(b, task.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => svc.DeleteAsync(b, task.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => svc.UpdateAsync(b, task.Id,
            new UpdateTaskRequest("x", null, TaskItemStatus.Done, TaskPriority.Low, null)));
        Assert.Empty((await svc.GetAllAsync(b, new TaskQuery())).Items);
    }

    [Fact]
    public async Task Update_Changes_Status_And_Sets_UpdatedAt()
    {
        var (db, a, _) = await SeedAsync();
        var svc = TestHelpers.NewTasks(db);
        var t = await svc.CreateAsync(a, new CreateTaskRequest("T", null, TaskPriority.Medium, null));
        var updated = await svc.UpdateAsync(a, t.Id, new UpdateTaskRequest("T2", null, TaskItemStatus.Done, TaskPriority.High, null));
        Assert.Equal(TaskItemStatus.Done, updated.Status);
        Assert.NotNull(updated.UpdatedAtUtc);
    }

    [Fact]
    public async Task Delete_Removes_The_Task()
    {
        var (db, a, _) = await SeedAsync();
        var svc = TestHelpers.NewTasks(db);
        var t = await svc.CreateAsync(a, new CreateTaskRequest("T", null, TaskPriority.Medium, null));
        await svc.DeleteAsync(a, t.Id);
        await Assert.ThrowsAsync<NotFoundException>(() => svc.GetByIdAsync(a, t.Id));
    }

    [Fact]
    public async Task Filtering_Searching_Sorting_And_Paging_Work()
    {
        var (db, a, _) = await SeedAsync();
        var svc = TestHelpers.NewTasks(db);
        for (int i = 1; i <= 12; i++)
            await svc.CreateAsync(a, new CreateTaskRequest($"Task {i:00}", i % 2 == 0 ? "even" : "odd",
                i % 3 == 0 ? TaskPriority.High : TaskPriority.Low, null));

        var high = await svc.GetAllAsync(a, new TaskQuery { Priority = TaskPriority.High });
        Assert.Equal(4, high.TotalCount);

        var search = await svc.GetAllAsync(a, new TaskQuery { Search = "even" });
        Assert.Equal(6, search.TotalCount);

        var page2 = await svc.GetAllAsync(a, new TaskQuery { SortBy = "title", Descending = false, Page = 2, PageSize = 5 });
        Assert.Equal(12, page2.TotalCount);
        Assert.Equal(3, page2.TotalPages);
        Assert.Equal("Task 06", page2.Items[0].Title);
    }

    [Fact]
    public void Validator_Rejects_Past_Due_Date_And_Empty_Title()
    {
        var v = new CreateTaskRequestValidator();
        Assert.False(v.Validate(new CreateTaskRequest("", null, TaskPriority.Low, null)).IsValid);
        Assert.False(v.Validate(new CreateTaskRequest("ok", null, TaskPriority.Low, DateTime.UtcNow.AddDays(-1))).IsValid);
        Assert.True(v.Validate(new CreateTaskRequest("ok", null, TaskPriority.Low, DateTime.UtcNow.AddDays(1))).IsValid);
    }

    [Fact]
    public void Register_Validator_Enforces_Password_Rules()
    {
        var v = new RegisterRequestValidator();
        Assert.False(v.Validate(new RegisterRequest("bad", "Mo", "short")).IsValid);
        Assert.True(v.Validate(new RegisterRequest("a@b.com", "Mo", "Passw0rdOK")).IsValid);
    }
}
