using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskManager.Api.Data;
using TaskManager.Api.DTOs;

namespace TaskManager.Tests;

/// Spins up the REAL API in memory (JWT, validation, middleware) with an in-memory DB instead of SQL Server.
public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = Guid.NewGuid().ToString();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing"); // so Program.cs does not try to run SQL Server migrations
        builder.ConfigureServices(services =>
        {
            var descriptors = services.Where(d =>
                d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                d.ServiceType == typeof(DbContextOptions)).ToList();
            foreach (var d in descriptors) services.Remove(d);
            services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(_dbName));
        });
    }
}

public class ApiIntegrationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // The API sends enums as text, so the test client must read them as text too
    private static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private async Task<HttpClient> LoggedInClientAsync(string email)
    {
        var client = factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "Test", "Passw0rdOK"));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var auth = (await res.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    [Fact]
    public async Task Tasks_Endpoint_Without_Token_Returns_401()
    {
        var res = await factory.CreateClient().GetAsync("/api/tasks");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Invalid_Body_Returns_400_With_Validation_Errors()
    {
        var client = await LoggedInClientAsync("v@x.com");
        var res = await client.PostAsJsonAsync("/api/tasks", new { title = "", priority = "High" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Full_Flow_Create_List_Update_Delete_And_Isolation_Between_Users()
    {
        var alice = await LoggedInClientAsync("alice@x.com");
        var bob = await LoggedInClientAsync("bob@x.com");

        var create = await alice.PostAsJsonAsync("/api/tasks", new { title = "Alice task", priority = "High" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var task = (await create.Content.ReadFromJsonAsync<TaskResponse>(Json))!;

        var list = await alice.GetFromJsonAsync<PagedResult<TaskResponse>>("/api/tasks?priority=High", Json);
        Assert.Single(list!.Items);

        // Bob cannot read Alice's task
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/tasks/{task.Id}")).StatusCode);

        var put = await alice.PutAsJsonAsync($"/api/tasks/{task.Id}",
            new { title = "Alice task", status = "Done", priority = "High" });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await alice.DeleteAsync($"/api/tasks/{task.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await alice.GetAsync($"/api/tasks/{task.Id}")).StatusCode);
    }

    [Fact]
    public async Task Duplicate_Register_Returns_409_ProblemDetails()
    {
        var client = factory.CreateClient();
        var body = new RegisterRequest("dup@x.com", "D", "Passw0rdOK");
        await client.PostAsJsonAsync("/api/auth/register", body);
        var second = await client.PostAsJsonAsync("/api/auth/register", body);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }
}
